using TradeJobbook.Domain.Scheduling;

namespace TradeJobbook.Application.Scheduling;

public interface IAppointmentRepository
{
    /// <summary>The technician's scheduled appointments that have not yet ended (including one in progress).</summary>
    Task<IReadOnlyList<BookedAppointment>> ListUnfinishedForTechnicianAsync(Guid technicianId, DateTime utcNow, CancellationToken ct);

    /// <summary>All scheduled appointments, for any technician, that overlap the given period.</summary>
    Task<IReadOnlyList<BookedAppointment>> ListScheduledOverlappingAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct);

    /// <summary>Scheduled appointments overlapping the period, with the job details shown on the weekly calendar.</summary>
    Task<IReadOnlyList<CalendarAppointment>> ListCalendarAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct);

    /// <summary>The technician's scheduled appointments starting in the period, with the job details, earliest first.</summary>
    Task<IReadOnlyList<MyJob>> ListJobsForTechnicianAsync(Guid technicianId, DateTime fromUtc, DateTime toUtc, CancellationToken ct);

    /// <summary>One of the technician's scheduled appointments, or null if it isn't theirs or isn't scheduled.</summary>
    Task<MyJob?> GetJobForTechnicianAsync(Guid technicianId, Guid appointmentId, CancellationToken ct);

    /// <summary>The work order's scheduled appointment, loaded for a change, or null if it has none.</summary>
    Task<Appointment?> GetScheduledForWorkOrderAsync(Guid workOrderId, CancellationToken ct);

    /// <summary>Adds the appointment to the current unit of work.</summary>
    void Add(Appointment appointment);
}
