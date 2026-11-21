using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.IntegrationTests.Support;

namespace TradeJobbook.IntegrationTests.Api;

[Collection(PostgresCollection.Name)]
public sealed class ErrorHandlingApiTests : ApiTestBase
{
    private const string SecretMessage = "Secret detail: Host=db;Password=hunter2";

    public ErrorHandlingApiTests(PostgresFixture postgres) : base(postgres)
    {
    }

    [Fact]
    public async Task UnexpectedException_Returns500WithoutInternalDetails()
    {
        // A test-only endpoint that throws, added after the real API pipeline. Nothing is added to the API itself.
        using var factory = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddTransient<IStartupFilter, ThrowingEndpointFilter>()));

        // Sign in first: with the fallback policy, every request needs a session, including this test-only path.
        var antiforgery = new AntiforgeryHeaderHandler();
        using var client = factory.CreateDefaultClient(new Uri("https://localhost"), antiforgery, new CookieContainerHandler());
        antiforgery.Token = await FetchAntiforgeryTokenAsync(client);
        (await client.PostAsJsonAsync("/api/auth/login", new { email = SignedInAdministratorEmail, password = TestUsers.Password }))
            .EnsureSuccessStatusCode();

        var response = await client.GetAsync("/test-only/throw");
        var raw = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("An unexpected error occurred.", raw);
        Assert.Contains("traceId", raw);
        Assert.DoesNotContain("hunter2", raw);
        Assert.DoesNotContain(nameof(InvalidOperationException), raw);
    }

    private sealed class ThrowingEndpointFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.Map("/test-only/throw", branch => branch.Run(_ => throw new InvalidOperationException(SecretMessage)));
        };
    }
}
