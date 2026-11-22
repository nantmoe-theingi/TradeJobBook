using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.Technicians;

namespace TradeJobbook.Application.Scheduling;

/// <summary>Whether one technician can take the proposed slot, and if not, why.</summary>
public sealed record TechnicianOption(
    Guid TechnicianId,
    string DisplayName,
    bool IsAvailable,
    IReadOnlyList<UnavailableReason> UnavailableReasons);

/// <summary>Every technician's availability for a proposed slot: available technicians first, then by name.</summary>
public sealed record TechnicianOptions(DateTime StartUtc, DateTime EndUtc, int DurationMinutes, IReadOnlyList<TechnicianOption> Technicians);

/// <summary>A scheduled appointment as shown on the weekly calendar.</summary>
public sealed record CalendarAppointment(
    Guid AppointmentId,
    Guid TechnicianId,
    Guid WorkOrderId,
    string WorkOrderReferenceNumber,
    string Title,
    ServiceRequestPriority Priority,
    string ServiceCategoryName,
    string CustomerName,
    string PropertyAddress,
    DateTime StartUtc,
    DateTime EndUtc);

/// <summary>Technicians as rows and the seven New Zealand days (Monday first) as columns.</summary>
public sealed record WeekSchedule(DateOnly WeekStart, DateTime StartUtc, DateTime EndUtc, IReadOnlyList<DateOnly> Days, IReadOnlyList<TechnicianWeek> Technicians);

/// <summary>
/// One technician's row: weekly working hours (New Zealand time), time off overlapping the week (times only; the
/// reason is shown on the technician's profile), and scheduled appointments overlapping the week.
/// </summary>
public sealed record TechnicianWeek(
    Guid TechnicianId,
    string DisplayName,
    bool IsActive,
    IReadOnlyList<WorkingHoursBlock> WorkingHours,
    IReadOnlyList<TimeOffPeriod> TimeOff,
    IReadOnlyList<CalendarAppointment> Appointments);

public sealed record TimeOffPeriod(Guid Id, DateTime StartUtc, DateTime EndUtc);

/// <summary>A booked appointment that blocks a profile change, and why.</summary>
public sealed record ConflictingAppointment(
    Guid AppointmentId,
    Guid WorkOrderId,
    string WorkOrderReferenceNumber,
    DateTime StartUtc,
    DateTime EndUtc,
    ProfileConflictReason Reason);
