using TradeJobbook.Domain.Customers;
using TradeJobbook.Domain.Properties;
using TradeJobbook.Domain.ServiceRequests;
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

    /// <summary>Stands in for the signed-in Owner or Administrator performing an action.</summary>
    public static readonly Guid AdminUserId = Guid.Parse("a0000000-0000-0000-0000-000000000001");

    public static ServiceRequest NewRequest(TradeType tradeType, ServiceCategory category)
    {
        var customer = NewCustomer();

        return ServiceRequest.Create(
            "SR-000001", customer, NewProperty(customer), tradeType, category, "Blocked sink", "Kitchen sink is blocked",
            ServiceRequestPriority.Normal, ServiceRequestSource.Phone, null, UtcNow);
    }

    public static ServiceRequest NewReviewedRequest(TradeType tradeType, ServiceCategory category)
    {
        var request = NewRequest(tradeType, category);
        request.MarkReviewed(AdminUserId, null, UtcNow);
        return request;
    }
}
