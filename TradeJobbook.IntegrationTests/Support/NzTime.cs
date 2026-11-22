namespace TradeJobbook.IntegrationTests.Support;

/// <summary>New Zealand dates and times for scheduling tests, always in the future relative to the real clock.</summary>
public static class NzTime
{
    private static readonly TimeZoneInfo Auckland = TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland");

    public static DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Auckland));

    /// <summary>The next Monday after today in New Zealand (never today), plus any extra weeks.</summary>
    public static DateOnly NextMonday(int extraWeeks = 0)
    {
        var daysUntilMonday = ((int)DayOfWeek.Monday - (int)Today.DayOfWeek + 7) % 7;
        return Today.AddDays((daysUntilMonday == 0 ? 7 : daysUntilMonday) + 7 * extraWeeks);
    }

    /// <summary>That New Zealand wall-clock time, with its correct UTC offset (+12 or +13).</summary>
    public static DateTimeOffset At(DateOnly date, int hour, int minute = 0)
    {
        var local = date.ToDateTime(new TimeOnly(hour, minute));
        return new DateTimeOffset(local, Auckland.GetUtcOffset(local));
    }

    /// <summary>For query strings: ISO 8601 with the "+" offset escaped.</summary>
    public static string Query(DateTimeOffset time) => Uri.EscapeDataString(time.ToString("yyyy-MM-ddTHH:mm:sszzz"));
}
