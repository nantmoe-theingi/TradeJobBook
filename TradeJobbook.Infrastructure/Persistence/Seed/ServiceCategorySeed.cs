namespace TradeJobbook.Infrastructure.Persistence.Seed;

/// <summary>
/// Starting service categories, linked to the seeded trade types. IDs are fixed so the same records
/// exist in every environment. Never change these values once a migration containing them has been applied.
/// </summary>
public static class ServiceCategorySeed
{
    public sealed record Category(Guid Id, Guid TradeTypeId, string Name);

    // Plumbing
    public static readonly Category BlockedDrain = new(new("ae0877f0-1ff1-494c-a486-2d2ddcdb184b"), TradeTypeSeed.PlumbingId, "Blocked drain");
    public static readonly Category BurstOrLeakingPipe = new(new("66e96b33-a4a1-4a75-a933-e52920b86834"), TradeTypeSeed.PlumbingId, "Burst or leaking pipe");
    public static readonly Category LeakingTapOrToilet = new(new("c3d56878-358f-4552-af2b-aa0ba0fd47b8"), TradeTypeSeed.PlumbingId, "Leaking tap or toilet");
    public static readonly Category HotWater = new(new("e3de5cbb-48c2-4b9b-a1fc-b2bd139bc8a0"), TradeTypeSeed.PlumbingId, "Hot water");
    public static readonly Category OtherPlumbing = new(new("069bede7-90a5-4afa-901a-ce46cac351d2"), TradeTypeSeed.PlumbingId, "Other plumbing");

    // Electrical
    public static readonly Category PowerOutage = new(new("ef598d2d-5af2-41a9-b964-3b97ac27cc84"), TradeTypeSeed.ElectricalId, "Power outage");
    public static readonly Category FaultyPowerPointOrSwitch = new(new("52b72722-67cb-4cfb-8fe4-4eaa024f2c1b"), TradeTypeSeed.ElectricalId, "Faulty power point or switch");
    public static readonly Category Lighting = new(new("9cb639fa-d160-4722-bf01-f2837b696aec"), TradeTypeSeed.ElectricalId, "Lighting");
    public static readonly Category Switchboard = new(new("c00a0e25-808f-4067-a62f-dd622d1825ce"), TradeTypeSeed.ElectricalId, "Switchboard");
    public static readonly Category OtherElectrical = new(new("0535d3c4-0e5e-486e-94cc-02445343343a"), TradeTypeSeed.ElectricalId, "Other electrical");

    public static readonly IReadOnlyList<Category> All =
    [
        BlockedDrain, BurstOrLeakingPipe, LeakingTapOrToilet, HotWater, OtherPlumbing,
        PowerOutage, FaultyPowerPointOrSwitch, Lighting, Switchboard, OtherElectrical
    ];
}
