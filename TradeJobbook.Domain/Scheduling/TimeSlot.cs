namespace TradeJobbook.Domain.Scheduling;

/// <summary>A period of time in UTC, including its start and excluding its end, so back-to-back slots don't overlap.</summary>
public sealed record TimeSlot(DateTime StartUtc, DateTime EndUtc)
{
    public bool Overlaps(DateTime otherStartUtc, DateTime otherEndUtc) => StartUtc < otherEndUtc && otherStartUtc < EndUtc;

    public int DurationMinutes => (int)(EndUtc - StartUtc).TotalMinutes;
}
