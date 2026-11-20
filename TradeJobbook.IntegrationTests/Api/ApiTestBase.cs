using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.IntegrationTests.Support;
using TradeJobbook.Infrastructure.Persistence;

namespace TradeJobbook.IntegrationTests.Api;

/// <summary>
/// Gives each API test its own migrated database, storage folder, and in-memory API host.
/// </summary>
[Collection(PostgresCollection.Name)]
public abstract class ApiTestBase : IAsyncLifetime
{
    private readonly PostgresFixture _postgres;

    protected ApiTestBase(PostgresFixture postgres) => _postgres = postgres;

    protected TestDatabase Database { get; private set; } = null!;
    protected ApiFactory Factory { get; private set; } = null!;
    protected HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Database = await TestDatabase.CreateAsync(_postgres);
        Factory = new ApiFactory(Database);
        Client = Factory.CreateClient();

        // Safety check: the API must be using this test's database, never a developer database.
        using var scope = Factory.Services.CreateScope();
        var apiDatabaseName = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetDbConnection().Database;
        Assert.Equal(Database.DatabaseName, apiDatabaseName);
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await Factory.DisposeAsync();
        await Database.DisposeAsync();
    }

    protected static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    /// <summary>The "detail" message from a Problem Details response.</summary>
    protected static async Task<string?> ReadProblemDetailAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await ReadJsonAsync(response);
        return body.TryGetProperty("detail", out var detail) ? detail.GetString() : null;
    }

    protected async Task<Guid> CreateCustomerAsync(string firstName = "Jane", string lastName = "Smith")
    {
        var response = await Client.PostAsJsonAsync("/api/customers", new { firstName, lastName, phone = "021 555 1234" });
        response.EnsureSuccessStatusCode();
        return (await ReadJsonAsync(response)).GetProperty("id").GetGuid();
    }

    protected async Task<Guid> CreatePropertyAsync(Guid customerId)
    {
        var response = await Client.PostAsJsonAsync(
            $"/api/customers/{customerId}/properties", new { streetAddress = "22 Queen Street", city = "Auckland" });
        response.EnsureSuccessStatusCode();
        return (await ReadJsonAsync(response)).GetProperty("id").GetGuid();
    }
}
