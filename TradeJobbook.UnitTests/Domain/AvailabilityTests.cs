using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.Technicians;
using TradeJobbook.Domain.Trades;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Domain;

public class AvailabilityTests
{
    // Monday 23 November 2026, 09:00 in Auckland (NZ daylight time, UTC+13) is 20:00 UTC on Sunday 22 November.
    private static readonly DateTime MondayNineAmNz = new(2026, 11, 22, 20, 0, 0, DateTimeKind.Utc);

    private readonly ServiceCategory _blockedDrain;
    private readonly ServiceCategory _hotWater;
    private readonly Technician _technician;

    public AvailabilityTests()
    {
        var plumbing = TestData.NewTradeType();
        _blockedDrain = TestData.NewCategory(plumbing, "Blocked drain");
        _hotWater = TestData.NewCategory(plumbing, "Hot water");
        _technician = Technician.Create(Guid.NewGuid(), null, TestData.UtcNow);
        _technician.SetSkills([_blockedDrain]);
    }

    private static TimeSlot Slot(DateTime startUtc, int minutes = 60) => new(startUtc, startUtc.AddMinutes(minutes));

    private BookedAppointment Booked(DateTime startUtc, int minutes = 60, Guid? technicianId = null) =>
        new(Guid.NewGuid(), technicianId ?? _technician.Id, Guid.NewGuid(), "WO-000009", _blockedDrain.Id, startUtc, startUtc.AddMinutes(minutes));

    private IReadOnlyList<UnavailableReason> Check(TimeSlot slot, Guid? categoryId = null, params BookedAppointment[] others) =>
        Availability.Check(_technician, categoryId ?? _blockedDrain.Id, slot, others);

    [Fact]
    public void ActiveQualifiedWorkingAndFree_IsAvailable()
    {
        Assert.Empty(Check(Slot(MondayNineAmNz)));
    }

    [Fact]
    public void Inactive_IsUnavailable()
    {
        _technician.Deactivate();

        Assert.Equal(new[] { UnavailableReason.Inactive }, Check(Slot(MondayNineAmNz)));
    }

    [Fact]
    public void WithoutTheSkill_IsNotQualified()
    {
        Assert.Equal(new[] { UnavailableReason.NotQualified }, Check(Slot(MondayNineAmNz), _hotWater.Id));
    }

    [Theory]
    [InlineData(-90, 60)]  // 07:30–08:30 starts before 08:00
    [InlineData(450, 60)]  // 16:30–17:30 ends after 17:00
    [InlineData(-60, 600)] // 08:00–18:00 is longer than the working day
    public void PartlyOutsideWorkingHours_IsUnavailable(int minutesFromNine, int duration)
    {
        Assert.Equal(
            new[] { UnavailableReason.OutsideWorkingHours },
            Check(Slot(MondayNineAmNz.AddMinutes(minutesFromNine), duration)));
    }

    [Fact]
    public void ExactlyTheWorkingDay_IsAvailable()
    {
        Assert.Empty(Check(Slot(MondayNineAmNz.AddHours(-1), 540))); // 08:00–17:00
    }

    [Fact]
    public void OnADayWithNoWorkingHours_IsUnavailable()
    {
        var saturdayNineAmNz = MondayNineAmNz.AddDays(-2);

        Assert.Equal(new[] { UnavailableReason.OutsideWorkingHours }, Check(Slot(saturdayNineAmNz)));
    }

    [Fact]
    public void WorkingHoursUseNewZealandTime_AcrossTheDaylightSavingChange()
    {
        // Sunday 27 September 2027 is the first day of NZ daylight time. Monday 09:00 NZDT is 20:00 UTC on Sunday,
        // while the previous Monday 09:00 NZST was 21:00 UTC.
        var mondayNineAmNzdt = new DateTime(2027, 9, 26, 20, 0, 0, DateTimeKind.Utc);
        var previousMondayNineAmNzst = new DateTime(2027, 9, 19, 21, 0, 0, DateTimeKind.Utc);

        Assert.Empty(Check(Slot(mondayNineAmNzdt)));
        Assert.Empty(Check(Slot(previousMondayNineAmNzst)));
        Assert.Equal(new[] { UnavailableReason.OutsideWorkingHours }, Check(Slot(previousMondayNineAmNzst.AddHours(-2))));
    }

    [Fact]
    public void OverlappingTimeOff_IsUnavailable_ButTimeOffEndingAtTheStartIsNot()
    {
        _technician.AddTimeOff(MondayNineAmNz.AddHours(-1), MondayNineAmNz, "Dentist", TestData.UtcNow);

        Assert.Empty(Check(Slot(MondayNineAmNz)));
        Assert.Equal(new[] { UnavailableReason.OnTimeOff }, Check(Slot(MondayNineAmNz.AddMinutes(-15))));
    }

    [Fact]
    public void OverlappingAppointment_IsUnavailable_ButBackToBackIsAllowed()
    {
        var before = Booked(MondayNineAmNz.AddHours(-1));
        var after = Booked(MondayNineAmNz.AddHours(1));

        Assert.Empty(Check(Slot(MondayNineAmNz), null, before, after));
        Assert.Equal(
            new[] { UnavailableReason.OverlappingAppointment },
            Check(Slot(MondayNineAmNz, 75), null, before, after));
    }

    [Fact]
    public void AnotherTechniciansAppointment_DoesNotCount()
    {
        Assert.Empty(Check(Slot(MondayNineAmNz), null, Booked(MondayNineAmNz, technicianId: Guid.NewGuid())));
    }

    [Fact]
    public void EveryReasonIsReported()
    {
        _technician.Deactivate();
        var saturdayNineAmNz = MondayNineAmNz.AddDays(-2);

        Assert.Equal(
            new[] { UnavailableReason.Inactive, UnavailableReason.NotQualified, UnavailableReason.OutsideWorkingHours, UnavailableReason.OverlappingAppointment },
            Check(Slot(saturdayNineAmNz), _hotWater.Id, Booked(saturdayNineAmNz)));
    }
}
