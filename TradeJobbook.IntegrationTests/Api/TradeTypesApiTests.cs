using System.Net;
using TradeJobbook.IntegrationTests.Support;
using TradeJobbook.Infrastructure.Persistence.Seed;

namespace TradeJobbook.IntegrationTests.Api;

[Collection(PostgresCollection.Name)]
public sealed class TradeTypesApiTests : ApiTestBase
{
    public TradeTypesApiTests(PostgresFixture postgres) : base(postgres)
    {
    }

    [Fact]
    public async Task GetTradeTypes_ReturnsSeededTradeTypes()
    {
        var response = await Client.GetAsync("/api/trade-types");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var tradeTypes = (await ReadJsonAsync(response)).EnumerateArray()
            .Select(t => (t.GetProperty("id").GetGuid(), t.GetProperty("name").GetString()));
        Assert.Equal(
            new (Guid, string?)[] { (TradeTypeSeed.ElectricalId, "Electrical"), (TradeTypeSeed.PlumbingId, "Plumbing") },
            tradeTypes);
    }

    [Fact]
    public async Task GetCategories_ReturnsSeededCategoriesForThatTradeType()
    {
        var response = await Client.GetAsync($"/api/trade-types/{TradeTypeSeed.ElectricalId}/service-categories");

        var names = (await ReadJsonAsync(response)).EnumerateArray().Select(c => c.GetProperty("name").GetString());
        Assert.Equal(
            new[] { "Faulty power point or switch", "Lighting", "Other electrical", "Power outage", "Switchboard" },
            names);
    }

    [Fact]
    public async Task GetCategories_UnknownTradeType_ReturnsEmptyList()
    {
        var response = await Client.GetAsync($"/api/trade-types/{Guid.NewGuid()}/service-categories");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty((await ReadJsonAsync(response)).EnumerateArray());
    }
}
