using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.Application.Common;
using TradeJobbook.IntegrationTests.Support;
using TradeJobbook.Infrastructure.Persistence;

namespace TradeJobbook.IntegrationTests.Api;

/// <summary>
/// Gives each API test its own migrated database, storage folder, and in-memory API host, with a
/// browser-like client that is signed in as an Administrator (unless a test class opts out).
/// </summary>
[Collection(PostgresCollection.Name)]
public abstract class ApiTestBase : IAsyncLifetime
{
    public const string SignedInAdministratorEmail = "test.admin@example.co.nz";

    private readonly PostgresFixture _postgres;

    protected ApiTestBase(PostgresFixture postgres) => _postgres = postgres;

    protected TestDatabase Database { get; private set; } = null!;
    protected ApiFactory Factory { get; private set; } = null!;

    /// <summary>Keeps cookies and sends the antiforgery token on POSTs, like the real frontend.</summary>
    protected HttpClient Client { get; private set; } = null!;
    protected AntiforgeryHeaderHandler ClientAntiforgery { get; private set; } = null!;

    /// <summary>Test classes that exercise sign-in itself start signed out instead.</summary>
    protected virtual bool StartSignedIn => true;

    /// <summary>
    /// HTTPS, because the session and antiforgery cookies are Secure outside Development and are only sent over HTTPS.
    /// The client keeps cookies between requests, like a browser.
    /// </summary>
    protected static readonly WebApplicationFactoryClientOptions HttpsClient = new() { BaseAddress = new Uri("https://localhost") };

    public async Task InitializeAsync()
    {
        Database = await TestDatabase.CreateAsync(_postgres);
        Factory = new ApiFactory(Database);
        (Client, ClientAntiforgery) = CreateBrowserClient();

        // Safety check: the API must be using this test's database, never a developer database.
        using (var scope = Factory.Services.CreateScope())
        {
            var apiDatabaseName = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetDbConnection().Database;
            Assert.Equal(Database.DatabaseName, apiDatabaseName);
        }

        if (StartSignedIn)
        {
            await SignInAsNewUserAsync(Client, ClientAntiforgery, SignedInAdministratorEmail, Roles.Administrator);
        }
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await Factory.DisposeAsync();
        await Database.DisposeAsync();
    }

    /// <summary>A new, signed-out browser-like client (its own cookies and antiforgery token).</summary>
    protected (HttpClient Client, AntiforgeryHeaderHandler Antiforgery) CreateBrowserClient()
    {
        var antiforgery = new AntiforgeryHeaderHandler();
        var client = Factory.CreateDefaultClient(new Uri("https://localhost"), antiforgery, new CookieContainerHandler());
        return (client, antiforgery);
    }

    /// <summary>Creates a user with the given role and signs the client in as them.</summary>
    protected async Task SignInAsNewUserAsync(HttpClient client, AntiforgeryHeaderHandler antiforgery, string email, string role)
    {
        await TestUsers.CreateAsync(Database, email, role, displayName: $"Test {role}");

        antiforgery.Token = await FetchAntiforgeryTokenAsync(client);
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = TestUsers.Password });
        login.EnsureSuccessStatusCode();

        // Antiforgery tokens are tied to the signed-in user, so fetch a new one after signing in.
        antiforgery.Token = await FetchAntiforgeryTokenAsync(client);
    }

    protected static async Task<string> FetchAntiforgeryTokenAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/auth/antiforgery");
        response.EnsureSuccessStatusCode();
        return (await ReadJsonAsync(response)).GetProperty("token").GetString()!;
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
