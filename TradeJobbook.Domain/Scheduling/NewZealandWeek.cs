using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.Scheduling;

/// <summary>A Monday-to-Sunday week in New Zealand time, used by the weekly schedule.</summary>
public sealed record NewZealandWeek
{
    private NewZealandWeek(DateOnly monday)
    {
        Monday = monday;
        Days = Enumerable.Range(0, 7).Select(monday.AddDays).ToList();
        StartUtc = NewZealandTime.ToUtc(monday.ToDateTime(TimeOnly.MinValue));
        EndUtc = NewZealandTime.ToUtc(monday.AddDays(7).ToDateTime(TimeOnly.MinValue));
    }

    public DateOnly Monday { get; }

    /// <summary>Monday to Sunday.</summary>
    public IReadOnlyList<DateOnly> Days { get; }

    /// <summary>Midnight at the start of Monday, New Zealand time, in UTC.</summary>
    public DateTime StartUtc { get; }

    /// <summary>Midnight at the end of Sunday, New Zealand time, in UTC (exclusive).</summary>
    public DateTime EndUtc { get; }

    public static NewZealandWeek StartingOn(DateOnly monday)
    {
        if (monday.DayOfWeek != DayOfWeek.Monday)
        {
            throw new DomainException("A schedule week must start on a Monday.");
        }

        return new NewZealandWeek(monday);
    }
}
