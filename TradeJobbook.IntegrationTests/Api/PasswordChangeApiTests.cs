using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.Api.Authentication;
using TradeJobbook.Domain.Audit;
using TradeJobbook.IntegrationTests.Support;

namespace TradeJobbook.IntegrationTests.Api;

/// <summary>The enforced change of a temporary password, and changing your own password.</summary>
[Collection(PostgresCollection.Name)]
public sealed class PasswordChangeApiTests : ApiTestBase
{
    private const string TechEmail = "tech@example.co.nz";
    private const string NewPassword = "My-Own-Password-77";

    public PasswordChangeApiTests(PostgresFixture postgres) : base(postgres)
    {
    }

    /// <summary>A technician signed in with their temporary password, in their own browser-like client.</summary>
    private async Task<(HttpClient Client, AntiforgeryHeaderHandler Antiforgery, string TemporaryPassword)> SignedInNewTechnicianAsync()
    {
        var (_, temporaryPassword) = await CreateTechnicianAsync(TechEmail);
        var (client, antiforgery) = CreateBrowserClient();
        var signedIn = await SignInAsync(client, antiforgery, TechEmail, temporaryPassword);
        Assert.Equal(HttpStatusCode.OK, signedIn.StatusCode);
        return (client, antiforgery, temporaryPassword);
    }

    private static Task<HttpResponseMessage> ChangePasswordAsync(HttpClient client, string? currentPassword, string? newPassword) =>
        client.PostAsJsonAsync("/api/auth/change-password", new { currentPassword, newPassword });

    [Fact]
    public async Task TemporaryPassword_SignInReportsTheChangeIsRequired_AndOtherEndpointsReturn403()
    {
        var (_, temporaryPassword) = await CreateTechnicianAsync(TechEmail);
        var (technician, antiforgery) = CreateBrowserClient();

        var signedIn = await SignInAsync(technician, antiforgery, TechEmail, temporaryPassword);

        Assert.True((await ReadJsonAsync(signedIn)).GetProperty("passwordChangeRequired").GetBoolean());

        var blockedGet = await technician.GetAsync("/api/trade-types");
        Assert.Equal(HttpStatusCode.Forbidden, blockedGet.StatusCode);
        Assert.Equal(PasswordChangeGate.Detail, await ReadProblemDetailAsync(blockedGet));
        Assert.Equal(HttpStatusCode.Forbidden, (await technician.PostAsJsonAsync("/api/customers", new { firstName = "A" })).StatusCode);

        // Still allowed: the current user, a fresh antiforgery token, and (below) sign-out.
        var me = await technician.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.True((await ReadJsonAsync(me)).GetProperty("passwordChangeRequired").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await technician.GetAsync("/api/auth/antiforgery")).StatusCode);
    }

    [Fact]
    public async Task SignOut_IsAllowedBeforeThePasswordIsChanged()
    {
        var (technician, _, _) = await SignedInNewTechnicianAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await technician.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await technician.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task ChangePassword_UnlocksTheApiInTheSameSession_AndIsAudited()
    {
        var (technician, antiforgery, temporaryPassword) = await SignedInNewTechnicianAsync();

        var response = await ChangePasswordAsync(technician, temporaryPassword, NewPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.False((await ReadJsonAsync(response)).GetProperty("passwordChangeRequired").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await technician.GetAsync("/api/trade-types")).StatusCode);
        Assert.False((await ReadJsonAsync(await technician.GetAsync("/api/auth/me"))).GetProperty("passwordChangeRequired").GetBoolean());

        // Only the new password works from now on.
        var (other, otherAntiforgery) = CreateBrowserClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync(other, otherAntiforgery, TechEmail, temporaryPassword)).StatusCode);
        var signedIn = await SignInAsync(other, otherAntiforgery, TechEmail, NewPassword);
        Assert.Equal(HttpStatusCode.OK, signedIn.StatusCode);
        Assert.False((await ReadJsonAsync(signedIn)).GetProperty("passwordChangeRequired").GetBoolean());

        var technicianUserId = await UserIdOfAsync(TechEmail);
        var auditEvent = (await GetAuditEventsAsync()).Last();
        Assert.Equal(
            (AuditTargetType.User, technicianUserId, AuditAction.PasswordChanged, technicianUserId, (string?)null),
            (auditEvent.TargetType, auditEvent.TargetId, auditEvent.Action, auditEvent.ActorUserId, auditEvent.Details));
    }

    [Theory]
    [InlineData("Wrong-Password-1", NewPassword, "The current password is incorrect.")]
    [InlineData(null, NewPassword, "Enter your current password and a new password.")]
    public async Task ChangePassword_WrongOrMissingCurrentPassword_Returns400_AndStaysBlocked(
        string? currentPassword, string newPassword, string expectedMessage)
    {
        var (technician, _, _) = await SignedInNewTechnicianAsync();

        var response = await ChangePasswordAsync(technician, currentPassword, newPassword);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(expectedMessage, await ReadProblemDetailAsync(response));
        Assert.Equal(HttpStatusCode.Forbidden, (await technician.GetAsync("/api/trade-types")).StatusCode);
        Assert.DoesNotContain(await GetAuditEventsAsync(), e => e.Action == AuditAction.PasswordChanged);
    }

    [Fact]
    public async Task ChangePassword_SameAsTheTemporaryPassword_Returns400()
    {
        var (technician, _, temporaryPassword) = await SignedInNewTechnicianAsync();

        var response = await ChangePasswordAsync(technician, temporaryPassword, temporaryPassword);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("The new password must be different from the current password.", await ReadProblemDetailAsync(response));
    }

    [Fact]
    public async Task ChangePassword_WeakNewPassword_Returns400WithThePolicyMessage()
    {
        var (technician, _, temporaryPassword) = await SignedInNewTechnicianAsync();

        var response = await ChangePasswordAsync(technician, temporaryPassword, "short");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("at least 12 characters", await ReadProblemDetailAsync(response));
        Assert.Equal(HttpStatusCode.Forbidden, (await technician.GetAsync("/api/trade-types")).StatusCode);
    }

    [Fact]
    public async Task ChangePassword_AnyUserCanChangeTheirOwnPassword()
    {
        // The base class signs in as an administrator, who never had a temporary password.
        var response = await ChangePasswordAsync(Client, TestUsers.Password, NewPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync("/api/customers?search=x")).StatusCode);
    }

    [Fact]
    public async Task ChangePassword_SignedOut_Returns401()
    {
        var (anonymous, antiforgery) = CreateBrowserClient();
        antiforgery.Token = await FetchAntiforgeryTokenAsync(anonymous);

        Assert.Equal(HttpStatusCode.Unauthorized, (await ChangePasswordAsync(anonymous, "a", "b")).StatusCode);
    }

    [Fact]
    public async Task ChangePassword_DoesNotExtendThe8HourSessionLimit()
    {
        var (_, temporaryPassword) = await CreateTechnicianAsync(TechEmail);
        var clock = new AdjustableTimeProvider(DateTimeOffset.UtcNow);
        await using var factory = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(clock)));
        var antiforgery = new AntiforgeryHeaderHandler();
        var technician = factory.CreateDefaultClient(new Uri("https://localhost"), antiforgery, new CookieContainerHandler());
        await SignInAsync(technician, antiforgery, TechEmail, temporaryPassword);

        // Activity every 20 minutes keeps the idle timeout sliding until the password is changed near the end.
        for (var minutes = 20; minutes <= 7 * 60 + 40; minutes += 20)
        {
            clock.Advance(TimeSpan.FromMinutes(20));
            Assert.Equal(HttpStatusCode.OK, (await technician.GetAsync("/api/auth/me")).StatusCode);
        }
        Assert.Equal(HttpStatusCode.OK, (await ChangePasswordAsync(technician, temporaryPassword, NewPassword)).StatusCode);

        clock.Advance(TimeSpan.FromMinutes(19));
        Assert.Equal(HttpStatusCode.OK, (await technician.GetAsync("/api/trade-types")).StatusCode);

        // 8 hours after the original sign-in, the session ends even though the password was changed recently.
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.Unauthorized, (await technician.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task ChangePassword_EndsTheUsersOtherSessionsWithin5Minutes()
    {
        var (_, temporaryPassword) = await CreateTechnicianAsync(TechEmail);
        var clock = new AdjustableTimeProvider(DateTimeOffset.UtcNow);
        await using var factory = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(clock)));
        var (phoneAntiforgery, laptopAntiforgery) = (new AntiforgeryHeaderHandler(), new AntiforgeryHeaderHandler());
        var phone = factory.CreateDefaultClient(new Uri("https://localhost"), phoneAntiforgery, new CookieContainerHandler());
        var laptop = factory.CreateDefaultClient(new Uri("https://localhost"), laptopAntiforgery, new CookieContainerHandler());
        await SignInAsync(phone, phoneAntiforgery, TechEmail, temporaryPassword);
        await SignInAsync(laptop, laptopAntiforgery, TechEmail, temporaryPassword);

        await ChangePasswordAsync(laptop, temporaryPassword, NewPassword);

        clock.Advance(TimeSpan.FromMinutes(6));
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await laptop.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task ChangePassword_EleventhAttemptWithinTenMinutes_Returns429()
    {
        var (technician, _, _) = await SignedInNewTechnicianAsync();

        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await ChangePasswordAsync(technician, "Wrong-Password-1", NewPassword)).StatusCode);
        }

        var limited = await ChangePasswordAsync(technician, "Wrong-Password-1", NewPassword);

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("Too many password change attempts. Please wait and try again.", await ReadProblemDetailAsync(limited));
    }
}
