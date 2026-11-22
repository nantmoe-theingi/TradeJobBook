using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Technicians;

namespace TradeJobbook.Domain.Scheduling;

/// <summary>Why a technician can't take a particular appointment slot.</summary>
public enum UnavailableReason
{
    Inactive = 1,
    NotQualified = 2,
    OutsideWorkingHours = 3,
    OnTimeOff = 4,
    OverlappingAppointment = 5
}

/// <summary>
/// The hard availability rules from CLAUDE.md: a technician can take a slot only if they are active, qualified for the
/// work order's category, working for the whole slot, not on time off, and free of overlapping scheduled appointments.
/// There is no outside-hours override and no travel buffer; back-to-back appointments are allowed.
/// </summary>
public static class Availability
{
    /// <summary>Every reason the technician can't take the slot; an empty list means they are available.</summary>
    /// <param name="otherAppointments">
    /// The technician's other scheduled appointments. When rescheduling, leave out the work order's current appointment.
    /// </param>
    public static IReadOnlyList<UnavailableReason> Check(
        Technician technician,
        Guid serviceCategoryId,
        TimeSlot slot,
        IEnumerable<BookedAppointment> otherAppointments)
    {
        ArgumentNullException.ThrowIfNull(technician);
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(otherAppointments);

        var reasons = new List<UnavailableReason>();

        if (!technician.IsActive)
        {
            reasons.Add(UnavailableReason.Inactive);
        }

        if (!technician.HasSkill(serviceCategoryId))
        {
            reasons.Add(UnavailableReason.NotQualified);
        }

        if (!IsWithinWorkingHours(technician.WorkingHours.Select(h => h.ToBlock()), slot))
        {
            reasons.Add(UnavailableReason.OutsideWorkingHours);
        }

        if (technician.TimeOff.Any(t => slot.Overlaps(t.StartUtc, t.EndUtc)))
        {
            reasons.Add(UnavailableReason.OnTimeOff);
        }

        if (otherAppointments.Any(a => a.TechnicianId == technician.Id && slot.Overlaps(a.StartUtc, a.EndUtc)))
        {
            reasons.Add(UnavailableReason.OverlappingAppointment);
        }

        return reasons;
    }

    /// <summary>
    /// True if the whole slot falls inside the working hours for its New Zealand weekday. Daylight saving is handled
    /// because the slot is converted to New Zealand wall-clock time first.
    /// </summary>
    public static bool IsWithinWorkingHours(IEnumerable<WorkingHoursBlock> workingHours, TimeSlot slot)
    {
        ArgumentNullException.ThrowIfNull(workingHours);
        ArgumentNullException.ThrowIfNull(slot);

        var localStart = NewZealandTime.ToLocal(slot.StartUtc);
        var localEnd = NewZealandTime.ToLocal(slot.EndUtc);

        if (localEnd.Date != localStart.Date)
        {
            return false;
        }

        var block = workingHours.SingleOrDefault(b => b.DayOfWeek == localStart.DayOfWeek);

        return block is not null
            && block.StartTime <= TimeOnly.FromDateTime(localStart)
            && TimeOnly.FromDateTime(localEnd) <= block.EndTime;
    }
}
