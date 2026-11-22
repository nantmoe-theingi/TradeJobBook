using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Domain;

public class NewZealandDaysTests
{
    [Fact]
    public void Between_CoversWholeNewZealandDays_InUtc()
    {
        var days = NewZealandDays.Between(new DateOnly(2026, 11, 23), new DateOnly(2026, 11, 24));

        // Midnight NZDT (UTC+13) is 11:00 UTC the previous day.
        Assert.Equal(new DateTime(2026, 11, 22, 11, 0, 0, DateTimeKind.Utc), days.StartUtc);
        Assert.Equal(new DateTime(2026, 11, 24, 11, 0, 0, DateTimeKind.Utc), days.EndUtc);
    }

    [Fact]
    public void Between_OneDay_AndThirtyOneDays_AreAllowed()
    {
        var day = new DateOnly(2026, 12, 1);

        Assert.Equal(day, NewZealandDays.Between(day, day).Last);
        Assert.Equal(day.AddDays(30), NewZealandDays.Between(day, day.AddDays(30)).Last);
    }

    [Fact]
    public void Between_EndBeforeStart_OrMoreThan31Days_Throws()
    {
        var day = new DateOnly(2026, 12, 1);

        Assert.Throws<DomainException>(() => NewZealandDays.Between(day, day.AddDays(-1)));
        var exception = Assert.Throws<DomainException>(() => NewZealandDays.Between(day, day.AddDays(31)));
        Assert.Equal("Choose a period of 31 days or fewer.", exception.Message);
    }

    [Fact]
    public void Today_IsTheNewZealandDate()
    {
        // 01:00 UTC on 20 November is 14:00 on 20 November in Auckland; 12:00 UTC is already 21 November there.
        Assert.Equal(TestData.NzToday, NewZealandDays.Today(TestData.UtcNow));
        Assert.Equal(new DateOnly(2026, 11, 21), NewZealandDays.Today(new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc)));
    }
}
