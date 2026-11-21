namespace TradeJobbook.IntegrationTests.Support;

/// <summary>A clock the test moves forward by hand, to test session timeouts without waiting.</summary>
public sealed class AdjustableTimeProvider : TimeProvider
{
    private DateTimeOffset _utcNow;

    public AdjustableTimeProvider(DateTimeOffset start) => _utcNow = start;

    public override DateTimeOffset GetUtcNow() => _utcNow;

    public void Advance(TimeSpan by) => _utcNow += by;
}
