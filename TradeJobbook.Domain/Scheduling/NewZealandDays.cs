using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.Scheduling;

/// <summary>A run of whole New Zealand days, from the start of the first to the end of the last, in UTC.</summary>
public sealed record NewZealandDays
{
    public const int MaxDays = 31;

    private NewZealandDays(DateOnly first, DateOnly last)
    {
        First = first;
        Last = last;
        StartUtc = NewZealandTime.ToUtc(first.ToDateTime(TimeOnly.MinValue));
        EndUtc = NewZealandTime.ToUtc(last.AddDays(1).ToDateTime(TimeOnly.MinValue));
    }

    public DateOnly First { get; }
    public DateOnly Last { get; }

    /// <summary>Midnight at the start of the first day, New Zealand time, in UTC.</summary>
    public DateTime StartUtc { get; }

    /// <summary>Midnight at the end of the last day, New Zealand time, in UTC (exclusive).</summary>
    public DateTime EndUtc { get; }

    /// <summary>The days from <paramref name="first"/> to <paramref name="last"/>, inclusive: at most 31 days.</summary>
    public static NewZealandDays Between(DateOnly first, DateOnly last)
    {
        if (last < first)
        {
            throw new DomainException("The end date must be on or after the start date.");
        }

        if (last.DayNumber - first.DayNumber + 1 > MaxDays)
        {
            throw new DomainException($"Choose a period of {MaxDays} days or fewer.");
        }

        return new NewZealandDays(first, last);
    }

    /// <summary>Today's date in New Zealand.</summary>
    public static DateOnly Today(DateTime utcNow) => NewZealandTime.Today(utcNow);
}
