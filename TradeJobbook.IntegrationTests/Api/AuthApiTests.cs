using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.Api.Authentication;
using TradeJobbook.Api.Controllers;
using TradeJobbook.Application.Common;
using TradeJobbook.Infrastructure.Identity;
using TradeJobbook.IntegrationTests.Support;

namespace TradeJobbook.IntegrationTests.Api;

[Collection(PostgresCollection.Name)]
public sealed class AuthApiTests : ApiTestBase
{
    private const string AdminEmail = "admin@example.co.nz";

    public AuthApiTests(PostgresFixture postgres) : base(postgres)
    {
    }

    // These tests exercise signing in themselves, so they start signed out.
    protected override bool StartSignedIn => false;

    // ---- helpers --------------------------------------------------------------

    private static async Task<string> GetAntiforgeryTokenAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/auth/antiforgery");
        response.EnsureSuccessStatusCode();
        return (await ReadJsonAsync(response)).GetProperty("token").GetString()!;
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string url, object? body, string? antiforgeryToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body ?? new { }) };
        if (antiforgeryToken is not null)
        {
            request.Headers.Add(AuthenticationSetup.AntiforgeryHeaderName, antiforgeryToken);
        }
        return client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        await PostAsync(client, "/api/auth/login", new { email, password }, await GetAntiforgeryTokenAsync(client));

    private static async Task<HttpStatusCode> MeStatusAsync(HttpClient client) => (await client.GetAsync("/api/auth/me")).StatusCode;

    /// <summary>A second copy of the API whose clock the test controls, for the session timeout tests.</summary>
    private (WebApplicationFactory<Program> Factory, HttpClient Client) CreateApiWithClock(AdjustableTimeProvider clock)
    {
        var factory = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(clock)));
        return (factory, factory.CreateClient(HttpsClient));
    }

    // ---- antiforgery ------------------------------------------------------------

    [Fact]
    public async Task Antiforgery_ReturnsToken_AndSetsHttpOnlyStrictCookie()
    {
        var response = await Client.GetAsync("/api/auth/antiforgery");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace((await ReadJsonAsync(response)).GetProperty("token").GetString()));
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("__Host-TradeJobbook.Antiforgery="));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    // ---- sign-in ----------------------------------------------------------------

    [Fact]
    public async Task Login_ValidCredentials_SetsSecureSessionCookie_AndReturnsUser()
    {
        var admin = await TestUsers.CreateAsync(Database, AdminEmail, Roles.Administrator, "Aroha Admin");

        var response = await LoginAsync(Client, AdminEmail, TestUsers.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(admin.Id, body.GetProperty("id").GetGuid());
        Assert.Equal(AdminEmail, body.GetProperty("email").GetString());
        Assert.Equal("Aroha Admin", body.GetProperty("displayName").GetString());
        Assert.Equal(new[] { Roles.Administrator }, body.GetProperty("roles").EnumerateArray().Select(r => r.GetString()));

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith($"{AuthenticationSetup.ProductionSessionCookieName}="));
        Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        // A browser-session cookie: no expiry date, so closing the browser ends the session.
        Assert.DoesNotContain("expires=", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Me_AfterLogin_ReturnsUser_AndWithoutSessionReturns401ProblemDetails()
    {
        await TestUsers.CreateAsync(Database, AdminEmail);

        var anonymous = await Client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal("Sign in to continue.", await ReadProblemDetailAsync(anonymous));

        await LoginAsync(Client, AdminEmail, TestUsers.Password);

        var me = await Client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(AdminEmail, (await ReadJsonAsync(me)).GetProperty("email").GetString());
    }

    [Fact]
    public async Task Login_WrongPasswordAndUnknownEmail_GiveTheSameGenericMessage_AndNoSession()
    {
        await TestUsers.CreateAsync(Database, AdminEmail);

        var wrongPassword = await LoginAsync(Client, AdminEmail, "Wrong-Password-1");
        var unknownEmail = await LoginAsync(Client, "nobody@example.co.nz", TestUsers.Password);

        foreach (var response in new[] { wrongPassword, unknownEmail })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal(AuthController.SignInFailedMessage, await ReadProblemDetailAsync(response));
            Assert.False(response.Headers.TryGetValues("Set-Cookie", out var cookies)
                && cookies.Any(c => c.StartsWith(AuthenticationSetup.ProductionSessionCookieName + "=")));
        }
        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(Client));
    }

    [Fact]
    public async Task Login_WithoutAntiforgeryToken_IsRejected()
    {
        await TestUsers.CreateAsync(Database, AdminEmail);

        var response = await PostAsync(Client, "/api/auth/login", new { email = AdminEmail, password = TestUsers.Password }, antiforgeryToken: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(Client));
    }

    [Fact]
    public async Task Login_FiveWrongPasswords_LockTheAccount_EvenTheCorrectPasswordIsRefused()
    {
        var admin = await TestUsers.CreateAsync(Database, AdminEmail);

        for (var attempt = 1; attempt <= 5; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(Client, AdminEmail, $"Wrong-Password-{attempt}")).StatusCode);
        }

        var lockedOut = await LoginAsync(Client, AdminEmail, TestUsers.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, lockedOut.StatusCode);
        Assert.Equal(AuthController.SignInFailedMessage, await ReadProblemDetailAsync(lockedOut));

        await using (var scope = Database.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var stored = await userManager.FindByIdAsync(admin.Id.ToString());
            Assert.True(await userManager.IsLockedOutAsync(stored!));
            var lockoutMinutes = (stored!.LockoutEnd!.Value - DateTimeOffset.UtcNow).TotalMinutes;
            Assert.InRange(lockoutMinutes, 14, 15.1);

            // Simulate the 15 minutes passing.
            await userManager.SetLockoutEndDateAsync(stored, DateTimeOffset.UtcNow.AddSeconds(-1));
        }

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(Client, AdminEmail, TestUsers.Password)).StatusCode);
    }

    [Fact]
    public async Task Login_EleventhAttemptWithinTenMinutes_Returns429WithRetryAfter()
    {
        var token = await GetAntiforgeryTokenAsync(Client);

        for (var attempt = 1; attempt <= 10; attempt++)
        {
            var allowed = await PostAsync(Client, "/api/auth/login", new { email = $"user{attempt}@example.co.nz", password = "x" }, token);
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        var limited = await PostAsync(Client, "/api/auth/login", new { email = "user11@example.co.nz", password = "x" }, token);

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("Too many sign-in attempts. Please wait and try again.", await ReadProblemDetailAsync(limited));
        Assert.True(limited.Headers.TryGetValues("Retry-After", out var retryAfter));
        Assert.True(int.Parse(retryAfter.Single()) > 0);
    }

    // ---- sign-out ---------------------------------------------------------------

    [Fact]
    public async Task Logout_EndsTheSession_AndNeedsAFreshAntiforgeryToken()
    {
        await TestUsers.CreateAsync(Database, AdminEmail);
        var tokenBeforeSignIn = await GetAntiforgeryTokenAsync(Client);
        await PostAsync(Client, "/api/auth/login", new { email = AdminEmail, password = TestUsers.Password }, tokenBeforeSignIn);

        // No token, and a token from before sign-in (tied to the anonymous visitor), are both refused.
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(Client, "/api/auth/logout", null, antiforgeryToken: null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(Client, "/api/auth/logout", null, tokenBeforeSignIn)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(Client));

        var logout = await PostAsync(Client, "/api/auth/logout", null, await GetAntiforgeryTokenAsync(Client));

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(Client));
    }

    // ---- session lifetime -------------------------------------------------------

    [Fact]
    public async Task Session_EndsAfter30MinutesIdle_ButActivityKeepsItAlive()
    {
        await TestUsers.CreateAsync(Database, AdminEmail);
        var clock = new AdjustableTimeProvider(new DateTimeOffset(2026, 11, 21, 8, 0, 0, TimeSpan.Zero));
        var (factory, client) = CreateApiWithClock(clock);
        await using var _ = factory;
        await LoginAsync(client, AdminEmail, TestUsers.Password);

        clock.Advance(TimeSpan.FromMinutes(29));
        Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(client));
        clock.Advance(TimeSpan.FromMinutes(29));
        Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(client));

        clock.Advance(TimeSpan.FromMinutes(31));
        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(client));
    }

    [Fact]
    public async Task Session_EndsExactly8HoursAfterSignIn_EvenWhileActive()
    {
        await TestUsers.CreateAsync(Database, AdminEmail);
        var clock = new AdjustableTimeProvider(new DateTimeOffset(2026, 11, 21, 8, 0, 0, TimeSpan.Zero));
        var (factory, client) = CreateApiWithClock(clock);
        await using var _ = factory;
        await LoginAsync(client, AdminEmail, TestUsers.Password);

        // A request every 20 minutes keeps the 30-minute idle timeout sliding the whole time...
        for (var minutes = 20; minutes < 8 * 60; minutes += 20)
        {
            clock.Advance(TimeSpan.FromMinutes(20));
            Assert.True(await MeStatusAsync(client) == HttpStatusCode.OK, $"Session should still be valid after {minutes} minutes.");
        }

        // ...but the absolute limit is counted from sign-in, so it still ends at 8 hours.
        clock.Advance(TimeSpan.FromMinutes(20));
        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(client));
    }

    [Fact]
    public async Task Session_EndsWithin5Minutes_WhenTheUsersSecurityStampChanges()
    {
        var admin = await TestUsers.CreateAsync(Database, AdminEmail);
        var clock = new AdjustableTimeProvider(new DateTimeOffset(2026, 11, 21, 8, 0, 0, TimeSpan.Zero));
        var (factory, client) = CreateApiWithClock(clock);
        await using var _ = factory;
        await LoginAsync(client, AdminEmail, TestUsers.Password);

        // E.g. the password was changed or the account disabled.
        await using (var scope = Database.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            await userManager.UpdateSecurityStampAsync((await userManager.FindByIdAsync(admin.Id.ToString()))!);
        }

        Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(client));
        clock.Advance(TimeSpan.FromMinutes(6));
        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(client));
    }
}
