using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.Scheduling;

/// <summary>
/// A technician booked for a work order at a set time. Cancelled appointments are kept for history: rescheduling
/// cancels the old appointment and creates a new one. A visit that happened is Completed, with its outcome; that is
/// done only through the work order (<see cref="WorkOrders.WorkOrder.Complete"/> and
/// <see cref="WorkOrders.WorkOrder.MarkNeedsAnotherVisit"/>), so the two never disagree.
/// </summary>
/// <remarks>
/// This class checks the appointment's own time rules. Whether the technician is available (active, qualified,
/// working, not on time off, not double-booked) is checked by the Application layer; the database also rejects
/// overlapping scheduled appointments for the same technician.
/// </remarks>
public sealed class Appointment
{
    public const int CancellationReasonMaxLength = 500;
    public const int OutcomeReasonMaxLength = 500;

    public Guid Id { get; private set; }
    public Guid WorkOrderId { get; private set; }
    public Guid TechnicianId { get; private set; }
    public DateTime StartUtc { get; private set; }
    public DateTime EndUtc { get; private set; }
    public AppointmentStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public DateTime? CancelledAtUtc { get; private set; }
    public Guid? CancelledByUserId { get; private set; }
    public string? CancellationReason { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public Guid? CompletedByUserId { get; private set; }
    public AppointmentOutcome? Outcome { get; private set; }

    /// <summary>Why another visit is needed; null when the job was completed.</summary>
    public string? OutcomeReason { get; private set; }

    // Required by Entity Framework Core when loading from the database.
    private Appointment()
    {
    }

    /// <summary>
    /// Books an appointment that starts in the future on a 15-minute boundary, lasts 15–600 minutes in 15-minute
    /// steps, and starts and ends on the same New Zealand day.
    /// </summary>
    public static Appointment Schedule(
        Guid workOrderId,
        Guid technicianId,
        DateTime startUtc,
        int durationMinutes,
        Guid scheduledByUserId,
        DateTime utcNow)
    {
        var slot = ValidateSlot(startUtc, durationMinutes, utcNow);

        return new Appointment
        {
            Id = Guid.NewGuid(),
            WorkOrderId = Guard.NotEmpty(workOrderId, "Work order"),
            TechnicianId = Guard.NotEmpty(technicianId, "Technician"),
            StartUtc = slot.StartUtc,
            EndUtc = slot.EndUtc,
            Status = AppointmentStatus.Scheduled,
            CreatedByUserId = Guard.NotEmpty(scheduledByUserId, "Scheduled by"),
            CreatedAtUtc = utcNow
        };
    }

    /// <summary>
    /// Checks a proposed appointment time without booking it (used to list which technicians are available), and
    /// returns its start and end. The same rules as <see cref="Schedule"/>.
    /// </summary>
    public static TimeSlot ValidateSlot(DateTime startUtc, int durationMinutes, DateTime utcNow)
    {
        var start = Guard.Utc(startUtc, "Appointment start");
        var now = Guard.Utc(utcNow, nameof(utcNow));
        var duration = SchedulingRules.EnsureValidDuration(durationMinutes, "Appointment duration");

        if (start <= now)
        {
            throw new DomainException("An appointment must start in the future.");
        }

        var localStart = NewZealandTime.ToLocal(start);

        if (localStart.Ticks % TimeSpan.TicksPerMinute != 0 || localStart.Minute % SchedulingRules.SlotMinutes != 0)
        {
            throw new DomainException("An appointment must start on a 15-minute boundary, such as 9:00, 9:15, 9:30 or 9:45.");
        }

        // Durations are real elapsed time, so a booking on a daylight-saving changeover day is still exact.
        var end = start.AddMinutes(duration);

        if (DateOnly.FromDateTime(NewZealandTime.ToLocal(end)) != DateOnly.FromDateTime(localStart))
        {
            throw new DomainException("An appointment must start and finish on the same day, in New Zealand time.");
        }

        return new TimeSlot(start, end);
    }

    public int DurationMinutes => (int)(EndUtc - StartUtc).TotalMinutes;

    /// <summary>True once the appointment's start time has been reached: the earliest a job can be started.</summary>
    public bool HasStarted(DateTime utcNow) => Guard.Utc(utcNow, nameof(utcNow)) >= StartUtc;

    public void Cancel(Guid cancelledByUserId, string reason, DateTime utcNow)
    {
        if (Status != AppointmentStatus.Scheduled)
        {
            throw new DomainException("Only a scheduled appointment can be cancelled.");
        }

        var cancelledBy = Guard.NotEmpty(cancelledByUserId, "Cancelled by");
        var cancellationReason = Guard.Required(reason, CancellationReasonMaxLength, "Cancellation reason");
        var cancelledAt = Guard.Utc(utcNow, "Cancellation date");

        CancelledByUserId = cancelledBy;
        CancellationReason = cancellationReason;
        CancelledAtUtc = cancelledAt;
        Status = AppointmentStatus.Cancelled;
    }

    /// <summary>The job was completed on this visit. Called only by the work order.</summary>
    internal void Complete(Guid completedByUserId, DateTime utcNow) =>
        Finish(AppointmentOutcome.JobCompleted, reason: null, completedByUserId, utcNow);

    /// <summary>The job needs another visit; the reason is required. Called only by the work order.</summary>
    internal void MarkNeedsAnotherVisit(Guid completedByUserId, string reason, DateTime utcNow) =>
        Finish(AppointmentOutcome.NeedsAnotherVisit, Guard.Required(reason, OutcomeReasonMaxLength, "Reason"), completedByUserId, utcNow);

    private void Finish(AppointmentOutcome outcome, string? reason, Guid completedByUserId, DateTime utcNow)
    {
        if (Status != AppointmentStatus.Scheduled)
        {
            throw new DomainException("This visit is no longer scheduled.");
        }

        var completedBy = Guard.NotEmpty(completedByUserId, "Completed by");
        var completedAt = Guard.Utc(utcNow, "Completion date");

        CompletedByUserId = completedBy;
        CompletedAtUtc = completedAt;
        Outcome = outcome;
        OutcomeReason = reason;
        Status = AppointmentStatus.Completed;
    }
}
