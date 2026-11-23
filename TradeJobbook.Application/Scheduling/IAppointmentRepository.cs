using TradeJobbook.Domain.Scheduling;

namespace TradeJobbook.Application.Scheduling;

/// <summary>Which work order and technician an appointment is for, and its status.</summary>
public sealed record AppointmentOwnership(Guid WorkOrderId, Guid TechnicianId, AppointmentStatus Status);

public interface IAppointmentRepository
{
    /// <summary>
    /// The technician's unfinished scheduled appointments: those that haven't ended, plus any whose job is in progress
    /// even after the booked end.
    /// </summary>
    Task<IReadOnlyList<BookedAppointment>> ListUnfinishedForTechnicianAsync(Guid technicianId, DateTime utcNow, CancellationToken ct);

    /// <summary>All scheduled appointments, for any technician, that overlap the given period.</summary>
    Task<IReadOnlyList<BookedAppointment>> ListScheduledOverlappingAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct);

    /// <summary>Scheduled and completed appointments overlapping the period, with the job details shown on the weekly calendar.</summary>
    Task<IReadOnlyList<CalendarAppointment>> ListCalendarAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct);

    /// <summary>
    /// The technician's scheduled and completed appointments starting in the period, with the job details, earliest first.
    /// The work order's status and summary are as stored; MyJobsService limits them for completed visits.
    /// </summary>
    Task<IReadOnlyList<MyJob>> ListJobsForTechnicianAsync(Guid technicianId, DateTime fromUtc, DateTime toUtc, CancellationToken ct);

    /// <summary>One of the technician's scheduled or completed appointments, or null if it isn't theirs or was cancelled.</summary>
    Task<MyJob?> GetJobForTechnicianAsync(Guid technicianId, Guid appointmentId, CancellationToken ct);

    /// <summary>Who an appointment belongs to and its status, read without loading it; null if there is no such appointment.</summary>
    Task<AppointmentOwnership?> GetOwnershipAsync(Guid appointmentId, CancellationToken ct);

    /// <summary>The appointment, loaded for a change. Call after locking its work order, so it reflects any change committed meanwhile.</summary>
    Task<Appointment?> GetForChangeAsync(Guid appointmentId, CancellationToken ct);

    /// <summary>The work order's scheduled appointment, loaded for a change, or null if it has none.</summary>
    Task<Appointment?> GetScheduledForWorkOrderAsync(Guid workOrderId, CancellationToken ct);

    /// <summary>Adds the appointment to the current unit of work.</summary>
    void Add(Appointment appointment);
}
