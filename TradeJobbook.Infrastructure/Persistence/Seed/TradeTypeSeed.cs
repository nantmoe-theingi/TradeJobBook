namespace TradeJobbook.Infrastructure.Persistence.Seed;

/// <summary>
/// Starting trade types. IDs are fixed so the same records exist in every environment.
/// Never change these values once a migration containing them has been applied.
/// </summary>
public static class TradeTypeSeed
{
    public static readonly Guid PlumbingId = new("03267ca6-6577-47c7-9804-83f5e2e7714c");
    public static readonly Guid ElectricalId = new("32b72431-67f8-406e-a424-b66301c6a26c");

    public const string PlumbingName = "Plumbing";
    public const string ElectricalName = "Electrical";
}
