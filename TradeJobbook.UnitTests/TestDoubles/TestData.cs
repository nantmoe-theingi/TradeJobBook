using TradeJobbook.Domain.Customers;
using TradeJobbook.Domain.Properties;
using TradeJobbook.Domain.Trades;

namespace TradeJobbook.UnitTests.TestDoubles;

/// <summary>
/// Builds valid Domain objects so each test only spells out the detail it cares about.
/// </summary>
public static class TestData
{
    // 01:00 UTC on 20 November 2026 is 14:00 on 20 November in Auckland (NZ daylight time, UTC+13).
    public static readonly DateTime UtcNow = new(2026, 11, 20, 1, 0, 0, DateTimeKind.Utc);
    public static readonly DateOnly NzToday = new(2026, 11, 20);

    public static Customer NewCustomer(string firstName = "Jane", string lastName = "Smith") =>
        Customer.Create(firstName, lastName, null, "021 555 1234", null, null, UtcNow);

    public static Property NewProperty(Customer owner) =>
        Property.Create(owner.Id, "22 Queen Street", "Auckland Central", "Auckland", "1010", null, UtcNow);

    public static TradeType NewTradeType(string name = "Plumbing") => TradeType.Create(name);

    public static ServiceCategory NewCategory(TradeType tradeType, string name = "Blocked drain") =>
        ServiceCategory.Create(tradeType.Id, name);
}
