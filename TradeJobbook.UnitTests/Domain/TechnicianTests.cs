using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Technicians;
using TradeJobbook.Domain.Trades;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Domain;

public class TechnicianTests
{
    private static readonly Guid UserId = Guid.Parse("b0000000-0000-0000-0000-000000000001");
    private static readonly TimeOnly Eight = new(8, 0);
    private static readonly TimeOnly Five = new(17, 0);

    private readonly TradeType _plumbing = TestData.NewTradeType("Plumbing");
    private readonly ServiceCategory _blockedDrain;
    private readonly ServiceCategory _hotWater;
    private readonly ServiceCategory _leak;

    public TechnicianTests()
    {
        _blockedDrain = TestData.NewCategory(_plumbing, "Blocked drain");
        _hotWater = TestData.NewCategory(_plumbing, "Hot water");
        _leak = TestData.NewCategory(_plumbing, "Leak");
    }

    private static Technician NewTechnician() => Technician.Create(UserId, "021 555 0000", TestData.UtcNow);

    [Fact]
    public void Create_IsActiveWithNoSkillsAndDefaultWeekdayHours()
    {
        var technician = NewTechnician();

        Assert.NotEqual(Guid.Empty, technician.Id);
        Assert.Equal(UserId, technician.UserId);
        Assert.Equal("021 555 0000", technician.Phone);
        Assert.True(technician.IsActive);
        Assert.Equal(TestData.UtcNow, technician.CreatedAtUtc);
        Assert.Empty(technician.Skills);
        Assert.Empty(technician.TimeOff);
        Assert.Equal(
            new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday },
            technician.WorkingHours.Select(h => h.DayOfWeek));
        Assert.All(technician.WorkingHours, h => Assert.Equal((Eight, Five), (h.StartTime, h.EndTime)));
    }

    [Fact]
    public void Create_NoUser_Throws()
    {
        Assert.Throws<DomainException>(() => Technician.Create(Guid.Empty, null, TestData.UtcNow));
    }

    [Fact]
    public void Create_InvalidPhone_Throws()
    {
        var exception = Assert.Throws<DomainException>(() => Technician.Create(UserId, "call me", TestData.UtcNow));

        Assert.Contains("Phone may only contain", exception.Message);
    }

    [Fact]
    public void ChangePhone_ReportsWhetherItChanged()
    {
        var technician = NewTechnician();

        Assert.False(technician.ChangePhone(" 021 555 0000 "));
        Assert.True(technician.ChangePhone(null));
        Assert.Null(technician.Phone);
    }

    [Fact]
    public void SetSkills_ReportsAddedAndRemovedCategories()
    {
        var technician = NewTechnician();
        technician.SetSkills(new[] { _blockedDrain, _hotWater });

        var changes = technician.SetSkills(new[] { _hotWater, _leak });

        Assert.Equal(new[] { _leak.Id }, changes.AddedCategoryIds);
        Assert.Equal(new[] { _blockedDrain.Id }, changes.RemovedCategoryIds);
        Assert.True(changes.HasChanges);
        Assert.True(technician.HasSkill(_hotWater.Id));
        Assert.True(technician.HasSkill(_leak.Id));
        Assert.False(technician.HasSkill(_blockedDrain.Id));
    }

    [Fact]
    public void SetSkills_DuplicatesAreStoredOnce()
    {
        var technician = NewTechnician();

        technician.SetSkills(new[] { _leak, _leak });

        Assert.Single(technician.Skills);
    }

    [Fact]
    public void SetSkills_SameSkills_ReportsNoChanges()
    {
        var technician = NewTechnician();
        technician.SetSkills(new[] { _leak });

        Assert.False(technician.SetSkills(new[] { _leak }).HasChanges);
    }

    [Fact]
    public void SetSkills_AddingInactiveCategory_ThrowsAndKeepsSkills()
    {
        var technician = NewTechnician();
        technician.SetSkills(new[] { _leak });
        _hotWater.Deactivate();

        Assert.Throws<DomainException>(() => technician.SetSkills(new[] { _hotWater }));

        Assert.True(technician.HasSkill(_leak.Id));
        Assert.False(technician.HasSkill(_hotWater.Id));
    }

    [Fact]
    public void SetSkills_KeepingCategoryDeactivatedLater_IsAllowed()
    {
        var technician = NewTechnician();
        technician.SetSkills(new[] { _leak });
        _leak.Deactivate();

        var changes = technician.SetSkills(new[] { _leak, _blockedDrain });

        Assert.Equal(new[] { _blockedDrain.Id }, changes.AddedCategoryIds);
        Assert.True(technician.HasSkill(_leak.Id));
    }

    [Fact]
    public void SetWorkingHours_ReplacesHoursAndRemovesDaysLeftOut()
    {
        var technician = NewTechnician();

        var changed = technician.SetWorkingHours(new[]
        {
            new WorkingHoursBlock(DayOfWeek.Monday, new TimeOnly(7, 0), new TimeOnly(15, 30)),
            new WorkingHoursBlock(DayOfWeek.Saturday, new TimeOnly(9, 0), new TimeOnly(12, 0))
        });

        Assert.True(changed);
        Assert.Equal(
            new[]
            {
                new WorkingHoursBlock(DayOfWeek.Monday, new TimeOnly(7, 0), new TimeOnly(15, 30)),
                new WorkingHoursBlock(DayOfWeek.Saturday, new TimeOnly(9, 0), new TimeOnly(12, 0))
            },
            technician.WorkingHours.Select(h => h.ToBlock()).OrderBy(b => b.DayOfWeek));
    }

    [Fact]
    public void SetWorkingHours_SameHoursInAnyOrder_ReportsNoChange()
    {
        var technician = NewTechnician();
        var sameHours = technician.WorkingHours.Select(h => h.ToBlock()).Reverse().ToList();

        Assert.False(technician.SetWorkingHours(sameHours));
    }

    [Fact]
    public void SetWorkingHours_NoBlocks_LeavesNoWorkingDays()
    {
        var technician = NewTechnician();

        Assert.True(technician.SetWorkingHours(Array.Empty<WorkingHoursBlock>()));
        Assert.Empty(technician.WorkingHours);
    }

    [Fact]
    public void SetWorkingHours_TwoBlocksOnOneDay_ThrowsAndKeepsHours()
    {
        var technician = NewTechnician();

        var exception = Assert.Throws<DomainException>(() => technician.SetWorkingHours(new[]
        {
            new WorkingHoursBlock(DayOfWeek.Monday, new TimeOnly(7, 0), new TimeOnly(11, 0)),
            new WorkingHoursBlock(DayOfWeek.Monday, new TimeOnly(12, 0), new TimeOnly(16, 0))
        }));

        Assert.Contains("only one block", exception.Message);
        Assert.Equal(5, technician.WorkingHours.Count);
    }

    [Theory]
    [InlineData(9, 9)]
    [InlineData(17, 8)]
    public void SetWorkingHours_StartNotBeforeEnd_Throws(int startHour, int endHour)
    {
        var technician = NewTechnician();

        Assert.Throws<DomainException>(() => technician.SetWorkingHours(new[]
        {
            new WorkingHoursBlock(DayOfWeek.Tuesday, new TimeOnly(startHour, 0), new TimeOnly(endHour, 0))
        }));
    }

    [Fact]
    public void SetWorkingHours_UndefinedDay_Throws()
    {
        var technician = NewTechnician();

        Assert.Throws<DomainException>(() => technician.SetWorkingHours(new[]
        {
            new WorkingHoursBlock((DayOfWeek)9, Eight, Five)
        }));
    }

    [Fact]
    public void AddTimeOff_Valid_IsAddedWithTrimmedReason()
    {
        var technician = NewTechnician();
        var start = TestData.UtcNow.AddDays(1);

        var timeOff = technician.AddTimeOff(start, start.AddHours(8), "  Dentist  ", TestData.UtcNow);

        Assert.Equal(timeOff, Assert.Single(technician.TimeOff));
        Assert.Equal((start, start.AddHours(8)), (timeOff.StartUtc, timeOff.EndUtc));
        Assert.Equal("Dentist", timeOff.Reason);
        Assert.Equal(technician.Id, timeOff.TechnicianId);
    }

    [Fact]
    public void AddTimeOff_AlreadyStartedButNotEnded_IsAllowed()
    {
        var technician = NewTechnician();

        technician.AddTimeOff(TestData.UtcNow.AddHours(-1), TestData.UtcNow.AddHours(3), "Sick", TestData.UtcNow);

        Assert.Single(technician.TimeOff);
    }

    [Fact]
    public void AddTimeOff_EndNotAfterStart_Throws()
    {
        var technician = NewTechnician();
        var start = TestData.UtcNow.AddDays(1);

        Assert.Throws<DomainException>(() => technician.AddTimeOff(start, start, "Leave", TestData.UtcNow));
        Assert.Empty(technician.TimeOff);
    }

    [Fact]
    public void AddTimeOff_EntirelyInThePast_Throws()
    {
        var technician = NewTechnician();

        var exception = Assert.Throws<DomainException>(() => technician.AddTimeOff(
            TestData.UtcNow.AddDays(-2), TestData.UtcNow, "Leave", TestData.UtcNow));

        Assert.Contains("entirely in the past", exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AddTimeOff_NoReason_Throws(string reason)
    {
        var technician = NewTechnician();
        var start = TestData.UtcNow.AddDays(1);

        Assert.Throws<DomainException>(() => technician.AddTimeOff(start, start.AddHours(1), reason, TestData.UtcNow));
    }

    [Fact]
    public void AddTimeOff_ReasonTooLong_Throws()
    {
        var technician = NewTechnician();
        var start = TestData.UtcNow.AddDays(1);
        var reason = new string('a', TechnicianTimeOff.ReasonMaxLength + 1);

        Assert.Throws<DomainException>(() => technician.AddTimeOff(start, start.AddHours(1), reason, TestData.UtcNow));
    }

    [Fact]
    public void AddTimeOff_LocalTimes_Throws()
    {
        var technician = NewTechnician();
        var localStart = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Local);

        Assert.Throws<DomainException>(
            () => technician.AddTimeOff(localStart, localStart.AddHours(1), "Leave", TestData.UtcNow));
    }

    [Fact]
    public void RemoveTimeOff_ReturnsTheRemovedEntry_OrNullWhenUnknown()
    {
        var technician = NewTechnician();
        var start = TestData.UtcNow.AddDays(1);
        var timeOff = technician.AddTimeOff(start, start.AddHours(1), "Leave", TestData.UtcNow);

        Assert.Null(technician.RemoveTimeOff(Guid.NewGuid()));
        Assert.Same(timeOff, technician.RemoveTimeOff(timeOff.Id));
        Assert.Empty(technician.TimeOff);
    }

    [Fact]
    public void DeactivateAndReactivate_ChangeStatus_AndRejectRepeats()
    {
        var technician = NewTechnician();

        technician.Deactivate();
        Assert.False(technician.IsActive);
        Assert.Throws<DomainException>(technician.Deactivate);

        technician.Reactivate();
        Assert.True(technician.IsActive);
        Assert.Throws<DomainException>(technician.Reactivate);
    }
}
