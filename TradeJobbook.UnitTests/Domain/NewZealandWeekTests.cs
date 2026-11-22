using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Scheduling;

namespace TradeJobbook.UnitTests.Domain;

public class NewZealandWeekTests
{
    [Fact]
    public void StartingOn_AMonday_CoversMondayToSundayInNewZealandTime()
    {
        var week = NewZealandWeek.StartingOn(new DateOnly(2026, 11, 23));

        Assert.Equal(new DateOnly(2026, 11, 29), week.Days[^1]);
        Assert.Equal(7, week.Days.Count);
        // Midnight NZDT (UTC+13) is 11:00 UTC the previous day.
        Assert.Equal(new DateTime(2026, 11, 22, 11, 0, 0, DateTimeKind.Utc), week.StartUtc);
        Assert.Equal(new DateTime(2026, 11, 29, 11, 0, 0, DateTimeKind.Utc), week.EndUtc);
    }

    [Fact]
    public void AWeekContainingTheDaylightSavingChange_Is167HoursLong()
    {
        // NZ daylight time starts on Sunday 26 September 2027, so that week loses an hour.
        var week = NewZealandWeek.StartingOn(new DateOnly(2027, 9, 20));

        Assert.Equal(TimeSpan.FromHours(167), week.EndUtc - week.StartUtc);
    }

    [Fact]
    public void StartingOn_AnotherDay_Throws()
    {
        var exception = Assert.Throws<DomainException>(() => NewZealandWeek.StartingOn(new DateOnly(2026, 11, 24)));

        Assert.Equal("A schedule week must start on a Monday.", exception.Message);
    }
}
