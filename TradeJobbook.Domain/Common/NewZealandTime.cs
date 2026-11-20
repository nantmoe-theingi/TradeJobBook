namespace TradeJobbook.Domain.Common;

/// <summary>
/// Converts UTC times to New Zealand local dates, including daylight saving.
/// </summary>
internal static class NewZealandTime
{
    // IANA time zone ID. Supported on macOS and Linux, and on Windows from .NET 6 onwards.
    private static readonly TimeZoneInfo TimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland");

    public static DateOnly Today(DateTime utcNow)
    {
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(Guard.Utc(utcNow, nameof(utcNow)), TimeZone);

        return DateOnly.FromDateTime(localNow);
    }
}
