using TradeJobbook.Application.Common;
using TradeJobbook.Application.Technicians;
using TradeJobbook.Application.Trades;
using TradeJobbook.Application.WorkOrders;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.Technicians;
using TradeJobbook.Domain.Trades;
using TradeJobbook.Domain.WorkOrders;

namespace TradeJobbook.Application.Scheduling;

/// <summary>
/// Scenario 2: Business Owners and Administrators find an available technician, schedule, reschedule or cancel a work
/// order's appointment, and view the weekly schedule.
/// </summary>
/// <remarks>
/// Scheduling, rescheduling and cancelling each run in one transaction that locks the work order's row and then (when
/// booking) the technician's row, always in that order, and re-checks every rule after taking the locks. A technician's
/// profile edits take the same technician lock, so a booking and a profile change can't interleave. The database's
/// exclusion constraint is the final guarantee against overlapping appointments.
/// </remarks>
public sealed class SchedulingService
{
    /// <summary>Used as the old appointment's cancellation reason when no reason is given for a reschedule.</summary>
    public const string DefaultRescheduleReason = "Rescheduled";

    private readonly IWorkOrderRepository _workOrderRepository;
    private readonly ITechnicianRepository _technicianRepository;
    private readonly IAppointmentRepository _appointmentRepository;
    private readonly ITradeCatalogRepository _tradeCatalogRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public SchedulingService(
        IWorkOrderRepository workOrderRepository,
        ITechnicianRepository technicianRepository,
        IAppointmentRepository appointmentRepository,
        ITradeCatalogRepository tradeCatalogRepository,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _workOrderRepository = workOrderRepository;
        _technicianRepository = technicianRepository;
        _appointmentRepository = appointmentRepository;
        _tradeCatalogRepository = tradeCatalogRepository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    private DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    /// <summary>
    /// Every technician's availability for the proposed slot, with the reasons each unavailable technician can't take
    /// it. A null duration uses the work order's estimate. When rescheduling, the work order's own current appointment
    /// is ignored, so its technician can be moved to an overlapping time.
    /// </summary>
    public async Task<TechnicianOptions> GetTechnicianOptionsAsync(
        Guid workOrderId, DateTime startUtc, int? durationMinutes, CancellationToken ct)
    {
        var workOrder = await _workOrderRepository.GetDetailsAsync(workOrderId, ct)
            ?? throw new NotFoundException(nameof(WorkOrder), workOrderId);

        await EnsureTradeAndCategoryStillActiveAsync(workOrder.TradeType.Id, workOrder.ServiceCategory.Id, ct);

        var slot = Appointment.ValidateSlot(startUtc, durationMinutes ?? workOrder.EstimatedDurationMinutes, UtcNow);
        var otherAppointments = await OtherAppointmentsAsync(workOrderId, slot, ct);
        var profiles = await _technicianRepository.ListProfilesAsync(ct);

        var options = profiles
            .Select(p =>
            {
                var reasons = Availability.Check(p.Technician, workOrder.ServiceCategory.Id, slot, otherAppointments);
                return new TechnicianOption(p.Technician.Id, p.DisplayName, reasons.Count == 0, reasons);
            })
            .OrderByDescending(o => o.IsAvailable)
            .ThenBy(o => o.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new TechnicianOptions(slot.StartUtc, slot.EndUtc, slot.DurationMinutes, options);
    }

    /// <summary>
    /// Books a technician for a Draft work order (first visit) or an On hold one (another visit); it becomes Scheduled
    /// (recorded in its status history).
    /// </summary>
    /// <exception cref="ConflictException">
    /// The work order is already scheduled, its category is no longer active, or the technician isn't available.
    /// </exception>
    public async Task<WorkOrderDetails> ScheduleAsync(
        Guid workOrderId, ScheduleAppointmentCommand command, Guid actorUserId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        var utcNow = UtcNow;

        await using (var transaction = await _unitOfWork.BeginTransactionAsync(ct))
        {
            var workOrder = await LockWorkOrderAsync(workOrderId, ct);

            // A first visit (Draft) or another visit after "needs another visit" (On hold).
            if (workOrder.Status is not (WorkOrderStatus.Draft or WorkOrderStatus.OnHold))
            {
                throw new ConflictException(WorkOrderStatusMessages.CantSchedule(workOrder.Status));
            }

            var appointment = await PrepareAppointmentAsync(workOrder, command, actorUserId, utcNow, ct);

            _appointmentRepository.Add(appointment);
            workOrder.MarkScheduled(actorUserId, utcNow);

            await _unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        return await GetWorkOrderAsync(workOrderId, ct);
    }

    /// <summary>
    /// Moves a Scheduled work order to a new time and/or technician. The old appointment is kept as Cancelled (with the
    /// given reason, or "Rescheduled") and a new one is created; the work order stays Scheduled. Every rule is checked
    /// before anything changes.
    /// </summary>
    public async Task<WorkOrderDetails> RescheduleAsync(
        Guid workOrderId, ScheduleAppointmentCommand command, string? reason, Guid actorUserId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        var utcNow = UtcNow;

        await using (var transaction = await _unitOfWork.BeginTransactionAsync(ct))
        {
            var workOrder = await LockWorkOrderAsync(workOrderId, ct);
            var current = await GetCurrentAppointmentAsync(workOrder, "This work order has no scheduled appointment to change. Schedule it instead.", ct);

            var replacement = await PrepareAppointmentAsync(workOrder, command, actorUserId, utcNow, ct);

            current.Cancel(actorUserId, string.IsNullOrWhiteSpace(reason) ? DefaultRescheduleReason : reason, utcNow);

            // Saved separately and first, so the database never sees two scheduled appointments for the work order
            // (or an overlap with the old time) while the new one is inserted.
            await _unitOfWork.SaveChangesAsync(ct);

            _appointmentRepository.Add(replacement);
            await _unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        return await GetWorkOrderAsync(workOrderId, ct);
    }

    /// <summary>
    /// Cancels a Scheduled work order's appointment (a reason of up to 500 characters is required). The work order
    /// returns to Draft for a first visit (so it can be edited and scheduled again), or to On hold for a later visit, with
    /// the reason in its status history.
    /// </summary>
    public async Task<WorkOrderDetails> CancelAppointmentAsync(Guid workOrderId, string? reason, Guid actorUserId, CancellationToken ct)
    {
        var utcNow = UtcNow;

        await using (var transaction = await _unitOfWork.BeginTransactionAsync(ct))
        {
            var workOrder = await LockWorkOrderAsync(workOrderId, ct);
            var current = await GetCurrentAppointmentAsync(workOrder, "This work order has no scheduled appointment to cancel.", ct);

            current.Cancel(actorUserId, reason ?? string.Empty, utcNow);
            workOrder.ReturnToUnscheduled(actorUserId, reason, utcNow);

            await _unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        return await GetWorkOrderAsync(workOrderId, ct);
    }

    /// <summary>
    /// The weekly schedule for the New Zealand week starting on <paramref name="monday"/>: active technicians (and any
    /// inactive technician with appointments that week), optionally only those with a skill in one trade.
    /// </summary>
    public async Task<WeekSchedule> GetWeekAsync(DateOnly monday, Guid? tradeTypeId, CancellationToken ct)
    {
        var week = NewZealandWeek.StartingOn(monday);

        HashSet<Guid>? tradeCategoryIds = null;
        if (tradeTypeId is { } id)
        {
            _ = await _tradeCatalogRepository.GetTradeTypeByIdAsync(id, ct) ?? throw new NotFoundException(nameof(TradeType), id);
            tradeCategoryIds = (await _tradeCatalogRepository.ListActiveCategoriesAsync(id, ct)).Select(c => c.Id).ToHashSet();
        }

        var profiles = await _technicianRepository.ListProfilesAsync(ct);
        var appointments = await _appointmentRepository.ListCalendarAsync(week.StartUtc, week.EndUtc, ct);
        var weekSlot = new TimeSlot(week.StartUtc, week.EndUtc);

        var rows = profiles
            .Where(p => p.Technician.IsActive || appointments.Any(a => a.TechnicianId == p.Technician.Id))
            .Where(p => tradeCategoryIds is null || p.Technician.Skills.Any(s => tradeCategoryIds.Contains(s.ServiceCategoryId)))
            .Select(p => new TechnicianWeek(
                p.Technician.Id,
                p.DisplayName,
                p.Technician.IsActive,
                p.Technician.WorkingHours.Select(h => h.ToBlock()).OrderBy(b => Weekdays.MondayFirst(b.DayOfWeek)).ToList(),
                p.Technician.TimeOff
                    .Where(t => weekSlot.Overlaps(t.StartUtc, t.EndUtc))
                    .OrderBy(t => t.StartUtc)
                    .Select(t => new TimeOffPeriod(t.Id, t.StartUtc, t.EndUtc))
                    .ToList(),
                appointments.Where(a => a.TechnicianId == p.Technician.Id).OrderBy(a => a.StartUtc).ToList()))
            .ToList();

        return new WeekSchedule(week.Monday, week.StartUtc, week.EndUtc, week.Days, rows);
    }

    private async Task<WorkOrder> LockWorkOrderAsync(Guid workOrderId, CancellationToken ct) =>
        await _workOrderRepository.GetForSchedulingAsync(workOrderId, ct)
            ?? throw new NotFoundException(nameof(WorkOrder), workOrderId);

    private async Task<Appointment> GetCurrentAppointmentAsync(WorkOrder workOrder, string notScheduledMessage, CancellationToken ct)
    {
        // Only a Scheduled work order's appointment can be changed: once the job is in progress, the technician decides
        // (with "needs another visit"), and a completed job is final.
        if (workOrder.Status != WorkOrderStatus.Scheduled)
        {
            throw new ConflictException(WorkOrderStatusMessages.NoAppointmentToChange(workOrder.Status, notScheduledMessage));
        }

        return await _appointmentRepository.GetScheduledForWorkOrderAsync(workOrder.Id, ct)
            ?? throw new InvalidOperationException($"Scheduled work order {workOrder.Id} has no scheduled appointment.");
    }

    /// <summary>
    /// Re-checks everything a booking depends on, after the work order is locked: the category is still active, the
    /// slot is valid, and (after locking the technician) the technician is available. Returns the new appointment.
    /// </summary>
    private async Task<Appointment> PrepareAppointmentAsync(
        WorkOrder workOrder, ScheduleAppointmentCommand command, Guid actorUserId, DateTime utcNow, CancellationToken ct)
    {
        await EnsureTradeAndCategoryStillActiveAsync(workOrder.TradeTypeId, workOrder.ServiceCategoryId, ct);

        var appointment = Appointment.Schedule(
            workOrder.Id, command.TechnicianId, command.StartUtc, command.DurationMinutes ?? workOrder.EstimatedDurationMinutes,
            actorUserId, utcNow);

        var technician = await _technicianRepository.GetForUpdateAsync(command.TechnicianId, ct)
            ?? throw new NotFoundException(nameof(Technician), command.TechnicianId);

        var slot = new TimeSlot(appointment.StartUtc, appointment.EndUtc);
        var reasons = Availability.Check(
            technician, workOrder.ServiceCategoryId, slot, await OtherAppointmentsAsync(workOrder.Id, slot, ct));

        if (reasons.Count > 0)
        {
            throw new ConflictException($"The technician isn't available at that time: {Describe(reasons)}.");
        }

        return appointment;
    }

    /// <summary>Scheduled appointments overlapping the slot, other than the work order's own (when rescheduling).</summary>
    private async Task<IReadOnlyList<BookedAppointment>> OtherAppointmentsAsync(Guid workOrderId, TimeSlot slot, CancellationToken ct) =>
        (await _appointmentRepository.ListScheduledOverlappingAsync(slot.StartUtc, slot.EndUtc, ct))
            .Where(a => a.WorkOrderId != workOrderId)
            .ToList();

    private async Task EnsureTradeAndCategoryStillActiveAsync(Guid tradeTypeId, Guid serviceCategoryId, CancellationToken ct)
    {
        var tradeType = await _tradeCatalogRepository.GetTradeTypeByIdAsync(tradeTypeId, ct);
        var category = await _tradeCatalogRepository.GetServiceCategoryByIdAsync(serviceCategoryId, ct);

        if (tradeType is not { IsActive: true } || category is not { IsActive: true } || category.TradeTypeId != tradeType.Id)
        {
            throw new ConflictException(
                "The work order's trade type or service category is no longer active. Edit the work order to choose an active category.");
        }
    }

    private async Task<WorkOrderDetails> GetWorkOrderAsync(Guid workOrderId, CancellationToken ct) =>
        await _workOrderRepository.GetDetailsAsync(workOrderId, ct)
            ?? throw new NotFoundException(nameof(WorkOrder), workOrderId);

    private static string Describe(IEnumerable<UnavailableReason> reasons) =>
        string.Join("; ", reasons.Select(reason => reason switch
        {
            UnavailableReason.Inactive => "they are inactive",
            UnavailableReason.NotQualified => "they don't have the skill for this service category",
            UnavailableReason.OutsideWorkingHours => "it is outside their working hours",
            UnavailableReason.OnTimeOff => "they are on time off",
            UnavailableReason.OverlappingAppointment => "they already have an appointment then",
            _ => reason.ToString()
        }));
}
