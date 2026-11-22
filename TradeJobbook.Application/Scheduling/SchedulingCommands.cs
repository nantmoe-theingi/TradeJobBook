namespace TradeJobbook.Application.Scheduling;

/// <summary>
/// Books (or rebooks) a technician for a work order. A null duration uses the work order's estimated duration.
/// </summary>
public sealed record ScheduleAppointmentCommand(Guid TechnicianId, DateTime StartUtc, int? DurationMinutes);
