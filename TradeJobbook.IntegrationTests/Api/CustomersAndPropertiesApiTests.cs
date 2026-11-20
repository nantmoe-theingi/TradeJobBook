using System.Net;
using System.Net.Http.Json;
using TradeJobbook.IntegrationTests.Support;

namespace TradeJobbook.IntegrationTests.Api;

[Collection(PostgresCollection.Name)]
public sealed class CustomersAndPropertiesApiTests : ApiTestBase
{
    public CustomersAndPropertiesApiTests(PostgresFixture postgres) : base(postgres)
    {
    }

    [Fact]
    public async Task PostCustomer_Valid_Returns201WithResponseFields()
    {
        var response = await Client.PostAsJsonAsync("/api/customers",
            new { firstName = " Jane ", lastName = "Smith", email = "jane@example.co.nz" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("Jane", body.GetProperty("firstName").GetString());
        Assert.Equal(
            new[] { "companyName", "createdAtUtc", "email", "firstName", "id", "lastName", "notes", "phone" },
            body.EnumerateObject().Select(p => p.Name).Order());
    }

    [Fact]
    public async Task PostCustomer_BreaksDomainRule_Returns400WithDomainMessage()
    {
        var response = await Client.PostAsJsonAsync("/api/customers", new { firstName = "Jane", lastName = "Smith" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("At least one contact method (phone or email) is required.", await ReadProblemDetailAsync(response));
    }

    [Fact]
    public async Task GetCustomers_Search_ReturnsMatches()
    {
        await CreateCustomerAsync("Jane", "Smith");
        await CreateCustomerAsync("Bob", "Brown");

        var results = await ReadJsonAsync(await Client.GetAsync("/api/customers?search=SMITH"));

        Assert.Equal("Jane", Assert.Single(results.EnumerateArray()).GetProperty("firstName").GetString());
        Assert.Empty((await ReadJsonAsync(await Client.GetAsync("/api/customers"))).EnumerateArray());
    }

    [Fact]
    public async Task PostProperty_ForExistingCustomer_Returns201_AndAppearsInList()
    {
        var customerId = await CreateCustomerAsync();

        var response = await Client.PostAsJsonAsync($"/api/customers/{customerId}/properties",
            new { streetAddress = "22 Queen Street", suburb = "Auckland Central", city = "Auckland", postcode = "1010" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(customerId, (await ReadJsonAsync(response)).GetProperty("customerId").GetGuid());

        var list = await ReadJsonAsync(await Client.GetAsync($"/api/customers/{customerId}/properties"));
        Assert.Equal("22 Queen Street", Assert.Single(list.EnumerateArray()).GetProperty("streetAddress").GetString());
    }

    [Fact]
    public async Task PostProperty_UnknownCustomer_Returns404()
    {
        var unknownId = Guid.NewGuid();

        var response = await Client.PostAsJsonAsync($"/api/customers/{unknownId}/properties",
            new { streetAddress = "22 Queen Street", city = "Auckland" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains(unknownId.ToString(), await ReadProblemDetailAsync(response));
    }

    [Fact]
    public async Task PostProperty_InvalidPostcode_Returns400()
    {
        var customerId = await CreateCustomerAsync();

        var response = await Client.PostAsJsonAsync($"/api/customers/{customerId}/properties",
            new { streetAddress = "22 Queen Street", city = "Auckland", postcode = "12a4" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Postcode must be four digits.", await ReadProblemDetailAsync(response));
    }
}
