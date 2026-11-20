using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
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
        using var client = factory.CreateClient();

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
