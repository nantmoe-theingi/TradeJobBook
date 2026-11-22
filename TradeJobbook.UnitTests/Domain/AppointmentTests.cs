using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Domain;

public class AppointmentTests
{
    private static readonly Guid WorkOrderId = Guid.Parse("c0000000-0000-0000-0000-000000000001");
    private static readonly Guid TechnicianId = Guid.Parse("c0000000-0000-0000-0000-000000000002");

    // 20:00 UTC on 20 November is 09:00 on 21 November in Auckland (NZ daylight time, UTC+13).
    private static readonly DateTime TomorrowNineAmNz = new(2026, 11, 20, 20, 0, 0, DateTimeKind.Utc);

    private static Appointment Schedule(DateTime? startUtc = null, int durationMinutes = 60, DateTime? utcNow = null) =>
        Appointment.Schedule(
            WorkOrderId, TechnicianId, startUtc ?? TomorrowNineAmNz, durationMinutes, TestData.AdminUserId,
            utcNow ?? TestData.UtcNow);

    [Fact]
    public void Schedule_Valid_IsScheduledWithEndFromDuration()
    {
        var appointment = Schedule(durationMinutes: 90);

        Assert.NotEqual(Guid.Empty, appointment.Id);
        Assert.Equal(WorkOrderId, appointment.WorkOrderId);
        Assert.Equal(TechnicianId, appointment.TechnicianId);
        Assert.Equal(AppointmentStatus.Scheduled, appointment.Status);
        Assert.Equal(TomorrowNineAmNz, appointment.StartUtc);
        Assert.Equal(TomorrowNineAmNz.AddMinutes(90), appointment.EndUtc);
        Assert.Equal(90, appointment.DurationMinutes);
        Assert.Equal((TestData.AdminUserId, TestData.UtcNow), (appointment.CreatedByUserId, appointment.CreatedAtUtc));
        Assert.Null(appointment.CancelledAtUtc);
    }

    [Fact]
    public void Schedule_FullWorkingDayAcrossUtcMidnight_IsAllowedBecauseItIsOneNzDay()
    {
        // 09:00–17:00 in Auckland is 20:00–04:00 UTC, so the UTC date changes but the New Zealand date does not.
        var appointment = Schedule(durationMinutes: 480);

        Assert.NotEqual(appointment.StartUtc.Date, appointment.EndUtc.Date);
    }

    [Fact]
    public void Schedule_CrossingNzMidnight_Throws()
    {
        // 10:00 UTC on 21 November is 23:00 in Auckland; two hours later is the next New Zealand day.
        var elevenPmNz = new DateTime(2026, 11, 21, 10, 0, 0, DateTimeKind.Utc);

        var exception = Assert.Throws<DomainException>(() => Schedule(elevenPmNz, durationMinutes: 120));

        Assert.Contains("same day", exception.Message);
    }

    [Fact]
    public void Schedule_EndingAtTheLastSlotOfTheNzDay_IsAllowed()
    {
        var elevenPmNz = new DateTime(2026, 11, 21, 10, 0, 0, DateTimeKind.Utc);

        Assert.Equal(45, Schedule(elevenPmNz, durationMinutes: 45).DurationMinutes);
    }

    [Fact]
    public void Schedule_OnDaylightSavingStartDay_UsesRealElapsedTime()
    {
        // NZ daylight saving starts at 02:00 on 26 September 2027, when clocks jump to 03:00.
        // 01:00 NZST (UTC+12) is 13:00 UTC on 25 September; two real hours later it is 04:00 NZDT.
        var oneAmNz = new DateTime(2027, 9, 25, 13, 0, 0, DateTimeKind.Utc);

        var appointment = Schedule(oneAmNz, durationMinutes: 120);

        Assert.Equal(oneAmNz.AddHours(2), appointment.EndUtc);
    }

    [Fact]
    public void Schedule_StartInThePast_Throws()
    {
        var exception = Assert.Throws<DomainException>(() => Schedule(TestData.UtcNow.AddHours(-1)));

        Assert.Contains("in the future", exception.Message);
    }

    [Fact]
    public void Schedule_StartNow_Throws()
    {
        Assert.Throws<DomainException>(() => Schedule(TestData.UtcNow));
    }

    [Theory]
    [InlineData(10, 0)]
    [InlineData(0, 30)]
    public void Schedule_NotOnA15MinuteBoundary_Throws(int minutes, int seconds)
    {
        var start = TomorrowNineAmNz.AddMinutes(minutes).AddSeconds(seconds);

        var exception = Assert.Throws<DomainException>(() => Schedule(start));

        Assert.Contains("15-minute boundary", exception.Message);
    }

    [Theory]
    [InlineData(15)]
    [InlineData(45)]
    public void Schedule_OnA15MinuteBoundary_Succeeds(int minutes)
    {
        Assert.Equal(TomorrowNineAmNz.AddMinutes(minutes), Schedule(TomorrowNineAmNz.AddMinutes(minutes)).StartUtc);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    [InlineData(615)]
    public void Schedule_DurationOutOfRangeOrNotInSteps_Throws(int minutes)
    {
        var exception = Assert.Throws<DomainException>(() => Schedule(durationMinutes: minutes));

        Assert.Contains("between 15 and 600 minutes", exception.Message);
    }

    [Fact]
    public void Schedule_NonUtcStart_Throws()
    {
        var unspecified = DateTime.SpecifyKind(TomorrowNineAmNz, DateTimeKind.Unspecified);

        Assert.Throws<DomainException>(() => Schedule(unspecified));
    }

    [Fact]
    public void Schedule_MissingTechnician_Throws()
    {
        Assert.Throws<DomainException>(() => Appointment.Schedule(
            WorkOrderId, Guid.Empty, TomorrowNineAmNz, 60, TestData.AdminUserId, TestData.UtcNow));
    }

    [Fact]
    public void Cancel_RecordsWhoWhenAndWhy()
    {
        var appointment = Schedule();
        var cancelledAt = TestData.UtcNow.AddMinutes(30);

        appointment.Cancel(TestData.AdminUserId, "  Customer not home  ", cancelledAt);

        Assert.Equal(AppointmentStatus.Cancelled, appointment.Status);
        Assert.Equal(TestData.AdminUserId, appointment.CancelledByUserId);
        Assert.Equal(cancelledAt, appointment.CancelledAtUtc);
        Assert.Equal("Customer not home", appointment.CancellationReason);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Cancel_NoReason_ThrowsAndStaysScheduled(string reason)
    {
        var appointment = Schedule();

        Assert.Throws<DomainException>(() => appointment.Cancel(TestData.AdminUserId, reason, TestData.UtcNow));

        Assert.Equal(AppointmentStatus.Scheduled, appointment.Status);
    }

    [Fact]
    public void Cancel_ReasonOf500Characters_IsAccepted_And501IsRejected()
    {
        Schedule().Cancel(TestData.AdminUserId, new string('a', 500), TestData.UtcNow);

        Assert.Throws<DomainException>(
            () => Schedule().Cancel(TestData.AdminUserId, new string('a', 501), TestData.UtcNow));
    }

    [Fact]
    public void Cancel_AlreadyCancelled_Throws()
    {
        var appointment = Schedule();
        appointment.Cancel(TestData.AdminUserId, "Rescheduled", TestData.UtcNow);

        Assert.Throws<DomainException>(() => appointment.Cancel(TestData.AdminUserId, "Again", TestData.UtcNow));
    }

    [Fact]
    public void ValidateSlot_ReturnsTheSlot_WithTheSameRulesAsSchedule()
    {
        var slot = Appointment.ValidateSlot(TomorrowNineAmNz, 90, TestData.UtcNow);

        Assert.Equal((TomorrowNineAmNz, TomorrowNineAmNz.AddMinutes(90), 90), (slot.StartUtc, slot.EndUtc, slot.DurationMinutes));
        Assert.Throws<DomainException>(() => Appointment.ValidateSlot(TomorrowNineAmNz.AddMinutes(10), 60, TestData.UtcNow));
        Assert.Throws<DomainException>(() => Appointment.ValidateSlot(TestData.UtcNow.AddHours(-1), 60, TestData.UtcNow));
    }

    [Fact]
    public void HasStarted_IsTrueFromTheStartTime()
    {
        var appointment = Schedule();

        Assert.False(appointment.HasStarted(TomorrowNineAmNz.AddSeconds(-1)));
        Assert.True(appointment.HasStarted(TomorrowNineAmNz));
        Assert.True(appointment.HasStarted(TomorrowNineAmNz.AddHours(3)));
    }

    [Fact]
    public void ANewAppointment_HasNoOutcome()
    {
        var appointment = Schedule();

        Assert.Null(appointment.Outcome);
        Assert.Null(appointment.CompletedAtUtc);
    }
}
