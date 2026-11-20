namespace TradeJobbook.UnitTests.TestDoubles;

/// <summary>A clock frozen at a chosen moment, so tests get the same "now" every time.</summary>
public sealed class FixedTimeProvider : TimeProvider
{
    private readonly DateTimeOffset _utcNow;

    public FixedTimeProvider(DateTime utcNow)
    {
        _utcNow = new DateTimeOffset(utcNow);
    }

    public override DateTimeOffset GetUtcNow() => _utcNow;
}
