using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.Api.Authentication;
using TradeJobbook.Application.Common;
using TradeJobbook.Infrastructure.Persistence.Seed;
using TradeJobbook.IntegrationTests.Support;

namespace TradeJobbook.IntegrationTests.Api;

/// <summary>Who can call which endpoint, and the antiforgery (CSRF) check on state-changing requests.</summary>
[Collection(PostgresCollection.Name)]
public sealed class AuthorizationApiTests : ApiTestBase
{
    public AuthorizationApiTests(PostgresFixture postgres) : base(postgres)
    {
    }

    private static readonly string AnyCustomerId = Guid.NewGuid().ToString();

    /// <summary>Every customer, property, and service request endpoint (Business Owner and Administrator only).</summary>
    public static TheoryData<string, string> ManageServiceRequestEndpoints => new()
    {
        { "GET", "/api/customers?search=smith" },
        { "POST", "/api/customers" },
        { "GET", $"/api/customers/{AnyCustomerId}/properties" },
        { "POST", $"/api/customers/{AnyCustomerId}/properties" },
        { "POST", "/api/service-requests" },
    };

    /// <summary>Lookups any signed-in user may read.</summary>
    public static TheoryData<string, string> SignedInUserEndpoints => new()
    {
        { "GET", "/api/trade-types" },
        { "GET", $"/api/trade-types/{TradeTypeSeed.PlumbingId}/service-categories" },
    };

    /// <summary>
    /// A request with the right kind of body for the endpoint. The service request endpoint only accepts
    /// multipart/form-data, and ASP.NET checks the content type before authorization.
    /// </summary>
    private static HttpRequestMessage Request(string method, string url)
    {
        HttpContent? content = method != "POST" ? null
            : url.StartsWith("/api/service-requests") ? new MultipartFormDataContent { { new StringContent("Blocked sink"), "title" } }
            : JsonContent.Create(new { });

        return new HttpRequestMessage(new HttpMethod(method), url) { Content = content };
    }

    [Theory]
    [MemberData(nameof(ManageServiceRequestEndpoints))]
    [MemberData(nameof(SignedInUserEndpoints))]
    public async Task Anonymous_Gets401ProblemDetails(string method, string url)
    {
        var (anonymous, _) = CreateBrowserClient();

        var response = await anonymous.SendAsync(Request(method, url));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Sign in to continue.", await ReadProblemDetailAsync(response));
    }

    [Theory]
    [MemberData(nameof(ManageServiceRequestEndpoints))]
    public async Task Technician_Gets403ProblemDetails(string method, string url)
    {
        var (technician, antiforgery) = CreateBrowserClient();
        await SignInAsNewUserAsync(technician, antiforgery, "tech@example.co.nz", Roles.Technician);

        var response = await technician.SendAsync(Request(method, url));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Your role does not have access to this resource.", await ReadProblemDetailAsync(response));
    }

    [Theory]
    [MemberData(nameof(SignedInUserEndpoints))]
    public async Task Technician_CanReadTradeTypesAndCategories(string method, string url)
    {
        var (technician, antiforgery) = CreateBrowserClient();
        await SignInAsNewUserAsync(technician, antiforgery, "tech@example.co.nz", Roles.Technician);

        Assert.Equal(HttpStatusCode.OK, (await technician.SendAsync(Request(method, url))).StatusCode);
    }

    [Fact]
    public async Task BusinessOwner_CanCreateAndSearchCustomers()
    {
        var (owner, antiforgery) = CreateBrowserClient();
        await SignInAsNewUserAsync(owner, antiforgery, "owner@example.co.nz", Roles.BusinessOwner);

        var created = await owner.PostAsJsonAsync("/api/customers", new { firstName = "Jane", lastName = "Smith", phone = "021 555 1234" });
        var search = await owner.GetAsync("/api/customers?search=smith");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.OK, search.StatusCode);
        Assert.Single((await ReadJsonAsync(search)).EnumerateArray());
    }

    [Fact]
    public async Task SignedInPost_WithoutAntiforgeryToken_IsRejected_AndCreatesNothing()
    {
        // Signed in as an administrator, but this request carries no antiforgery token.
        ClientAntiforgery.Token = null;

        var response = await Client.PostAsJsonAsync("/api/customers", new { firstName = "Jane", lastName = "Smith", phone = "021 555 1234" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ValidateAntiforgeryHeaderAttribute.FailureMessage, await ReadProblemDetailAsync(response));
        Assert.Empty((await ReadJsonAsync(await Client.GetAsync("/api/customers?search=smith"))).EnumerateArray());
    }

    [Fact]
    public async Task SignedInPost_WithAnInvalidAntiforgeryToken_IsRejected()
    {
        ClientAntiforgery.Token = "not-a-real-token";

        var response = await Client.PostAsJsonAsync("/api/customers", new { firstName = "Jane", lastName = "Smith", phone = "021 555 1234" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SignedInGet_DoesNotNeedAnAntiforgeryToken()
    {
        ClientAntiforgery.Token = null;

        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync("/api/customers?search=smith")).StatusCode);
    }

    [Fact]
    public async Task AnEndpointWithoutAnyAuthorizeAttribute_IsStillProtected_ByTheFallbackPolicy()
    {
        // A test-only endpoint with no [Authorize], added after the real pipeline. Nothing is added to the API itself.
        await using var factory = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddTransient<IStartupFilter, UnmarkedEndpointFilter>()));
        var signedOut = factory.CreateClient(HttpsClient);

        var response = await signedOut.GetAsync("/test-only/unmarked");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private sealed class UnmarkedEndpointFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.UseRouting();
            app.UseAuthorization();
            app.UseEndpoints(endpoints => endpoints.MapGet("/test-only/unmarked", () => Results.Ok("secret")));
        };
    }
}
