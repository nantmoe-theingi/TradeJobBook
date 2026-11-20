using TradeJobbook.Application.Common;

namespace TradeJobbook.UnitTests.TestDoubles;

/// <summary>Hands out SR-000001, SR-000002, ... and counts how many numbers were taken.</summary>
public sealed class FakeServiceRequestNumberGenerator : IServiceRequestNumberGenerator
{
    public int CallCount { get; private set; }

    public Task<string> NextAsync(CancellationToken ct)
    {
        CallCount++;
        return Task.FromResult($"SR-{CallCount:D6}");
    }
}
