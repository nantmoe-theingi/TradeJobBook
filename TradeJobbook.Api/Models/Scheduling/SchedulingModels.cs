using System.ComponentModel.DataAnnotations;
using TradeJobbook.Application.Scheduling;
using TradeJobbook.Domain.Technicians;

namespace TradeJobbook.Api.Models.Scheduling;

/// <summary>
/// Request body for scheduling or rescheduling. Start includes its UTC offset (for example
/// "2026-11-23T09:00:00+13:00") and must be on a 15-minute boundary in New Zealand time. Leave out durationMinutes to
/// use the work order's estimate.
/// </summary>
public record ScheduleAppointmentRequest(
    [Required] Guid? TechnicianId,
    [Required] DateTimeOffset? Start,
    int? DurationMinutes)
{
    // [Required] has already guaranteed the nullable values are present when this is called.
    public ScheduleAppointmentCommand ToCommand() => new(TechnicianId!.Value, Start!.Value.UtcDateTime, DurationMinutes);
}

/// <summary>
/// Request body for rescheduling or reassigning. The optional reason (up to 500 characters) is recorded on the old,
/// cancelled appointment; "Rescheduled" is used if it is left out.
/// </summary>
public sealed record RescheduleAppointmentRequest(
    [Required] Guid? TechnicianId,
    [Required] DateTimeOffset? Start,
    int? DurationMinutes,
    string? Reason)
    : ScheduleAppointmentRequest(TechnicianId, Start, DurationMinutes);

/// <summary>Request body for cancelling an appointment. The reason is required (up to 500 characters).</summary>
public sealed record CancelAppointmentRequest(string? Reason);

/// <summary>Every technician's availability for the proposed slot, available technicians first.</summary>
public sealed record TechnicianOptionsResponse(
    DateTime StartUtc, DateTime EndUtc, int DurationMinutes, IReadOnlyList<TechnicianOptionResponse> Technicians)
{
    public static TechnicianOptionsResponse From(TechnicianOptions options) => new(
        options.StartUtc,
        options.EndUtc,
        options.DurationMinutes,
        options.Technicians
            .Select(t => new TechnicianOptionResponse(
                t.TechnicianId, t.DisplayName, t.IsAvailable, t.UnavailableReasons.Select(r => r.ToString()).ToList()))
            .ToList());
}

/// <summary>
/// One technician's availability. UnavailableReasons uses these names: Inactive, NotQualified, OutsideWorkingHours,
/// OnTimeOff, OverlappingAppointment.
/// </summary>
public sealed record TechnicianOptionResponse(
    Guid TechnicianId, string DisplayName, bool IsAvailable, IReadOnlyList<string> UnavailableReasons);

/// <summary>
/// The weekly schedule: technicians as rows and the seven New Zealand days (Monday first) as columns. All times are
/// UTC; working hours are New Zealand wall-clock times.
/// </summary>
public sealed record WeekScheduleResponse(
    DateOnly WeekStart, DateTime StartUtc, DateTime EndUtc, IReadOnlyList<DateOnly> Days, IReadOnlyList<TechnicianWeekResponse> Technicians)
{
    public static WeekScheduleResponse From(WeekSchedule week) => new(
        week.WeekStart,
        week.StartUtc,
        week.EndUtc,
        week.Days,
        week.Technicians
            .Select(t => new TechnicianWeekResponse(
                t.TechnicianId,
                t.DisplayName,
                t.IsActive,
                t.WorkingHours.Select(WorkingHoursBlockResponse.From).ToList(),
                t.TimeOff.Select(o => new TimeOffPeriodResponse(o.Id, o.StartUtc, o.EndUtc)).ToList(),
                t.Appointments.Select(CalendarAppointmentResponse.From).ToList()))
            .ToList());
}

public sealed record TechnicianWeekResponse(
    Guid TechnicianId,
    string DisplayName,
    bool IsActive,
    IReadOnlyList<WorkingHoursBlockResponse> WorkingHours,
    IReadOnlyList<TimeOffPeriodResponse> TimeOff,
    IReadOnlyList<CalendarAppointmentResponse> Appointments);

public sealed record WorkingHoursBlockResponse(string DayOfWeek, TimeOnly StartTime, TimeOnly EndTime)
{
    public static WorkingHoursBlockResponse From(WorkingHoursBlock block) =>
        new(block.DayOfWeek.ToString(), block.StartTime, block.EndTime);
}

/// <summary>Time off overlapping the week. The reason is shown on the technician's profile, not the calendar.</summary>
public sealed record TimeOffPeriodResponse(Guid Id, DateTime StartUtc, DateTime EndUtc);

/// <summary>
/// An appointment on the weekly calendar. AppointmentStatus is Scheduled or Completed (cancelled ones aren't shown);
/// Outcome is set once completed (JobCompleted or NeedsAnotherVisit); WorkOrderStatus shows where the job now stands,
/// for example InProgress.
/// </summary>
public sealed record CalendarAppointmentResponse(
    Guid AppointmentId,
    Guid WorkOrderId,
    string WorkOrderReferenceNumber,
    string Title,
    string Priority,
    string ServiceCategoryName,
    string CustomerName,
    string PropertyAddress,
    DateTime StartUtc,
    DateTime EndUtc,
    string AppointmentStatus,
    string? Outcome,
    string WorkOrderStatus)
{
    public static CalendarAppointmentResponse From(CalendarAppointment appointment) => new(
        appointment.AppointmentId,
        appointment.WorkOrderId,
        appointment.WorkOrderReferenceNumber,
        appointment.Title,
        appointment.Priority.ToString(),
        appointment.ServiceCategoryName,
        appointment.CustomerName,
        appointment.PropertyAddress,
        appointment.StartUtc,
        appointment.EndUtc,
        appointment.AppointmentStatus.ToString(),
        appointment.Outcome?.ToString(),
        appointment.WorkOrderStatus.ToString());
}

/// <summary>
/// A scheduled appointment that blocks a technician profile change (listed in a 409 response's
/// "conflictingAppointments"). Reason is SkillRemoved, OutsideNewWorkingHours, OverlapsTimeOff or TechnicianDeactivated.
/// </summary>
public sealed record ConflictingAppointmentResponse(
    Guid AppointmentId, Guid WorkOrderId, string WorkOrderReferenceNumber, DateTime StartUtc, DateTime EndUtc, string Reason)
{
    public static ConflictingAppointmentResponse From(ConflictingAppointment conflict) => new(
        conflict.AppointmentId, conflict.WorkOrderId, conflict.WorkOrderReferenceNumber,
        conflict.StartUtc, conflict.EndUtc, conflict.Reason.ToString());
}
