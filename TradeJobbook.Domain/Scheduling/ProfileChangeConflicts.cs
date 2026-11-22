using TradeJobbook.Domain.Technicians;

namespace TradeJobbook.Domain.Scheduling;

/// <summary>Why a booked appointment stops a change to the technician's profile.</summary>
public enum ProfileConflictReason
{
    SkillRemoved = 1,
    OutsideNewWorkingHours = 2,
    OverlapsTimeOff = 3,
    TechnicianDeactivated = 4
}

public sealed record ProfileConflict(BookedAppointment Appointment, ProfileConflictReason Reason);

/// <summary>
/// Finds the booked appointments a profile change would break. Pass the technician's scheduled appointments that have
/// not yet ended (including one in progress); any conflict means the change must be rejected so the appointments can be
/// reassigned first.
/// </summary>
public static class ProfileChangeConflicts
{
    public static IReadOnlyList<ProfileConflict> ForRemovedSkills(
        IEnumerable<Guid> removedCategoryIds, IEnumerable<BookedAppointment> bookedAppointments)
    {
        var removed = removedCategoryIds.ToHashSet();

        return Conflicts(bookedAppointments, a => removed.Contains(a.ServiceCategoryId), ProfileConflictReason.SkillRemoved);
    }

    public static IReadOnlyList<ProfileConflict> ForWorkingHours(
        IEnumerable<WorkingHoursBlock> newWorkingHours, IEnumerable<BookedAppointment> bookedAppointments)
    {
        var hours = newWorkingHours.ToList();

        return Conflicts(
            bookedAppointments, a => !Availability.IsWithinWorkingHours(hours, a.Slot), ProfileConflictReason.OutsideNewWorkingHours);
    }

    public static IReadOnlyList<ProfileConflict> ForTimeOff(
        DateTime startUtc, DateTime endUtc, IEnumerable<BookedAppointment> bookedAppointments) =>
        Conflicts(bookedAppointments, a => a.Slot.Overlaps(startUtc, endUtc), ProfileConflictReason.OverlapsTimeOff);

    public static IReadOnlyList<ProfileConflict> ForDeactivation(IEnumerable<BookedAppointment> bookedAppointments) =>
        Conflicts(bookedAppointments, _ => true, ProfileConflictReason.TechnicianDeactivated);

    private static IReadOnlyList<ProfileConflict> Conflicts(
        IEnumerable<BookedAppointment> bookedAppointments, Func<BookedAppointment, bool> isAffected, ProfileConflictReason reason) =>
        bookedAppointments
            .Where(isAffected)
            .OrderBy(a => a.StartUtc)
            .Select(a => new ProfileConflict(a, reason))
            .ToList();
}
