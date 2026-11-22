namespace TradeJobbook.Domain.Common;

/// <summary>
/// Converts UTC times to New Zealand local times and dates, including daylight saving.
/// </summary>
internal static class NewZealandTime
{
    // IANA time zone ID. Supported on macOS and Linux, and on Windows from .NET 6 onwards.
    private static readonly TimeZoneInfo TimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland");

    public static DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(Guard.Utc(utc, nameof(utc)), TimeZone);

    public static DateOnly Today(DateTime utcNow) => DateOnly.FromDateTime(ToLocal(utcNow));

    /// <summary>
    /// Converts a New Zealand wall-clock time to UTC. A time skipped when daylight saving starts is moved forward an
    /// hour; a time that happens twice when it ends is taken as the first (daylight) occurrence.
    /// </summary>
    public static DateTime ToUtc(DateTime local)
    {
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);

        if (TimeZone.IsInvalidTime(unspecified))
        {
            unspecified = unspecified.AddHours(1);
        }

        var offset = TimeZone.IsAmbiguousTime(unspecified)
            ? TimeZone.GetAmbiguousTimeOffsets(unspecified).Max()
            : TimeZone.GetUtcOffset(unspecified);

        return DateTime.SpecifyKind(unspecified - offset, DateTimeKind.Utc);
    }
}
