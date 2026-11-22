using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.Technicians;

namespace TradeJobbook.UnitTests.Domain;

public class ProfileChangeConflictsTests
{
    private static readonly DateTime MondayNineAmNz = new(2026, 11, 22, 20, 0, 0, DateTimeKind.Utc);
    private static readonly Guid BlockedDrain = Guid.NewGuid();
    private static readonly Guid HotWater = Guid.NewGuid();

    private static BookedAppointment Booked(DateTime startUtc, Guid categoryId, int minutes = 60) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "WO-000001", categoryId, startUtc, startUtc.AddMinutes(minutes));

    private readonly BookedAppointment _drainMonday = Booked(MondayNineAmNz, BlockedDrain);
    private readonly BookedAppointment _hotWaterTuesday = Booked(MondayNineAmNz.AddDays(1).AddHours(6), HotWater); // 15:00–16:00

    [Fact]
    public void RemovedSkills_ConflictOnlyWithAppointmentsNeedingThem()
    {
        var conflict = Assert.Single(ProfileChangeConflicts.ForRemovedSkills([BlockedDrain], [_drainMonday, _hotWaterTuesday]));

        Assert.Equal((_drainMonday, ProfileConflictReason.SkillRemoved), (conflict.Appointment, conflict.Reason));
    }

    [Fact]
    public void NewWorkingHours_ConflictWithAppointmentsOutsideThem()
    {
        // Tuesday now finishes at 14:00, so the 15:00 appointment falls outside; Monday is unchanged.
        var hours = new[]
        {
            new WorkingHoursBlock(DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(17, 0)),
            new WorkingHoursBlock(DayOfWeek.Tuesday, new TimeOnly(8, 0), new TimeOnly(14, 0))
        };

        var conflict = Assert.Single(ProfileChangeConflicts.ForWorkingHours(hours, [_drainMonday, _hotWaterTuesday]));

        Assert.Equal((_hotWaterTuesday, ProfileConflictReason.OutsideNewWorkingHours), (conflict.Appointment, conflict.Reason));
    }

    [Fact]
    public void TimeOff_ConflictsWithOverlappingAppointments_NotAdjacentOnes()
    {
        Assert.Empty(ProfileChangeConflicts.ForTimeOff(MondayNineAmNz.AddHours(1), MondayNineAmNz.AddHours(3), [_drainMonday]));

        var conflict = Assert.Single(ProfileChangeConflicts.ForTimeOff(MondayNineAmNz.AddMinutes(45), MondayNineAmNz.AddHours(3), [_drainMonday]));
        Assert.Equal(ProfileConflictReason.OverlapsTimeOff, conflict.Reason);
    }

    [Fact]
    public void Deactivation_ConflictsWithEveryBookedAppointment_InTimeOrder()
    {
        var conflicts = ProfileChangeConflicts.ForDeactivation([_hotWaterTuesday, _drainMonday]);

        Assert.Equal(new[] { _drainMonday, _hotWaterTuesday }, conflicts.Select(c => c.Appointment));
        Assert.All(conflicts, c => Assert.Equal(ProfileConflictReason.TechnicianDeactivated, c.Reason));
    }

    [Fact]
    public void NoBookedAppointments_NoConflicts()
    {
        Assert.Empty(ProfileChangeConflicts.ForDeactivation([]));
        Assert.Empty(ProfileChangeConflicts.ForWorkingHours([], []));
    }
}
