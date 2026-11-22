using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TradeJobbook.Api.Controllers;
using TradeJobbook.Application.Common;
using TradeJobbook.Domain.Audit;
using TradeJobbook.Infrastructure.Identity;
using TradeJobbook.Infrastructure.Persistence;
using TradeJobbook.Infrastructure.Persistence.Seed;
using TradeJobbook.IntegrationTests.Support;

namespace TradeJobbook.IntegrationTests.Api;

/// <summary>Scenario 2, step 2: adding technicians and managing their accounts and profiles.</summary>
[Collection(PostgresCollection.Name)]
public sealed class TechniciansApiTests : ApiTestBase
{
    private const string TechEmail = "tech@example.co.nz";

    // Seeded plumbing categories (ServiceCategorySeed).
    private static readonly Guid[] PlumbingCategoryIds = ServiceCategorySeed.All
        .Where(c => c.TradeTypeId == TradeTypeSeed.PlumbingId)
        .Select(c => c.Id)
        .Order()
        .ToArray();

    public TechniciansApiTests(PostgresFixture postgres) : base(postgres)
    {
    }

    private static readonly string AnyId = Guid.NewGuid().ToString();

    public static TheoryData<string, string> TechnicianEndpoints => new()
    {
        { "GET", "/api/technicians" },
        { "GET", $"/api/technicians/{AnyId}" },
        { "POST", "/api/technicians" },
        { "PUT", $"/api/technicians/{AnyId}" },
        { "PUT", $"/api/technicians/{AnyId}/skills" },
        { "PUT", $"/api/technicians/{AnyId}/working-hours" },
        { "POST", $"/api/technicians/{AnyId}/time-off" },
        { "DELETE", $"/api/technicians/{AnyId}/time-off/{AnyId}" },
        { "POST", $"/api/technicians/{AnyId}/deactivate" },
        { "POST", $"/api/technicians/{AnyId}/reactivate" },
        { "POST", $"/api/technicians/{AnyId}/temporary-password" },
    };

    private Guid AdminUserId => UserIdOfAsync(SignedInAdministratorEmail).GetAwaiter().GetResult();

    private async Task<JsonElement> GetTechnicianAsync(Guid id)
    {
        var response = await Client.GetAsync($"/api/technicians/{id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadJsonAsync(response);
    }

    private static List<Guid> SkillIds(JsonElement technician) =>
        technician.GetProperty("serviceCategoryIds").EnumerateArray().Select(e => e.GetGuid()).ToList();

    private (WebApplicationFactory<Program> Factory, HttpClient Client, AntiforgeryHeaderHandler Antiforgery) CreateApiWithClock(
        AdjustableTimeProvider clock)
    {
        var factory = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(clock)));
        var antiforgery = new AntiforgeryHeaderHandler();
        var client = factory.CreateDefaultClient(
            new Uri("https://localhost"), antiforgery, new CookieContainerHandler());
        return (factory, client, antiforgery);
    }

    // ---- access -----------------------------------------------------------------

    [Theory]
    [MemberData(nameof(TechnicianEndpoints))]
    public async Task Anonymous_Gets401(string method, string url)
    {
        var (anonymous, _) = CreateBrowserClient();

        var response = await anonymous.SendAsync(new HttpRequestMessage(new HttpMethod(method), url) { Content = JsonContent.Create(new { }) });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(TechnicianEndpoints))]
    public async Task Technician_Gets403(string method, string url)
    {
        var (technician, antiforgery) = CreateBrowserClient();
        await SignInAsNewUserAsync(technician, antiforgery, "other.tech@example.co.nz", Roles.Technician);

        var response = await technician.SendAsync(new HttpRequestMessage(new HttpMethod(method), url) { Content = JsonContent.Create(new { }) });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Your role does not have access to this resource.", await ReadProblemDetailAsync(response));
    }

    [Fact]
    public async Task BusinessOwner_CanAddTechnicians()
    {
        var (owner, antiforgery) = CreateBrowserClient();
        await SignInAsNewUserAsync(owner, antiforgery, "owner@example.co.nz", Roles.BusinessOwner);

        var response = await owner.PostAsJsonAsync("/api/technicians", new { email = TechEmail, displayName = "Tama Technician" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(await UserIdOfAsync("owner@example.co.nz"), Assert.Single(await GetAuditEventsAsync()).ActorUserId);
    }

    // ---- adding a technician ----------------------------------------------------------

    [Fact]
    public async Task Create_ReturnsTheTemporaryPasswordOnce_WithDefaultHours_AndAuditsIt()
    {
        var response = await Client.PostAsJsonAsync(
            "/api/technicians", new { email = $"  {TechEmail} ", displayName = " Tama Technician ", phone = "021 555 0101" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        var body = await ReadJsonAsync(response);
        var technician = body.GetProperty("technician");
        var id = technician.GetProperty("id").GetGuid();
        var temporaryPassword = body.GetProperty("temporaryPassword").GetString()!;

        Assert.Equal($"/api/technicians/{id}", response.Headers.Location?.AbsolutePath);
        Assert.Equal(16, temporaryPassword.Length);
        Assert.Equal(TechEmail, technician.GetProperty("email").GetString());
        Assert.Equal("Tama Technician", technician.GetProperty("displayName").GetString());
        Assert.True(technician.GetProperty("isActive").GetBoolean());
        Assert.Empty(SkillIds(technician));
        Assert.Equal(
            new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday" },
            technician.GetProperty("workingHours").EnumerateArray().Select(h => h.GetProperty("dayOfWeek").GetString()));
        Assert.All(technician.GetProperty("workingHours").EnumerateArray(), h =>
            Assert.Equal(("08:00:00", "17:00:00"), (h.GetProperty("startTime").GetString(), h.GetProperty("endTime").GetString())));

        // The password is shown in this response only: it isn't part of the technician's details.
        Assert.DoesNotContain(temporaryPassword, (await (await Client.GetAsync($"/api/technicians/{id}")).Content.ReadAsStringAsync()));

        await using (var scope = Database.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var account = (await userManager.FindByEmailAsync(TechEmail))!;
            Assert.True(account.MustChangePassword);
            Assert.True(account.LockoutEnabled);
            Assert.Equal(new[] { Roles.Technician }, await userManager.GetRolesAsync(account));
            Assert.True(await userManager.CheckPasswordAsync(account, temporaryPassword));
            Assert.DoesNotContain(temporaryPassword, account.PasswordHash);
        }

        var auditEvent = Assert.Single(await GetAuditEventsAsync());
        Assert.Equal(
            (AuditTargetType.Technician, id, AuditAction.TechnicianAccountCreated, AdminUserId, (string?)null),
            (auditEvent.TargetType, auditEvent.TargetId, auditEvent.Action, auditEvent.ActorUserId, auditEvent.Details));
    }

    [Fact]
    public async Task Create_EmailThatAlreadyHasAnAccount_Returns409_AndAddsNothing()
    {
        await CreateTechnicianAsync(TechEmail);

        var response = await Client.PostAsJsonAsync("/api/technicians", new { email = "TECH@example.co.nz", displayName = "Another" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("An account with this email address already exists.", await ReadProblemDetailAsync(response));
        Assert.Single((await ReadJsonAsync(await Client.GetAsync("/api/technicians"))).EnumerateArray());
        Assert.Single(await GetAuditEventsAsync());
    }

    [Theory]
    [InlineData("not-an-email", "Tama", null)]
    [InlineData("", "Tama", null)]
    [InlineData(TechEmail, "  ", null)]
    [InlineData(TechEmail, "Tama", "call me")]
    public async Task Create_InvalidInput_Returns400_AndCreatesNoAccount(string email, string displayName, string? phone)
    {
        var response = await Client.PostAsJsonAsync("/api/technicians", new { email, displayName, phone });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty((await ReadJsonAsync(await Client.GetAsync("/api/technicians"))).EnumerateArray());
        Assert.Empty(await GetAuditEventsAsync());

        await using var scope = Database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.Users.AnyAsync(u => u.NormalizedEmail == TechEmail.ToUpperInvariant()));
    }

    // ---- reading -----------------------------------------------------------------------

    [Fact]
    public async Task List_ReturnsActiveAndInactiveTechnicians_ByName()
    {
        var (zara, _) = await CreateTechnicianAsync("zara@example.co.nz", "Zara");
        await CreateTechnicianAsync("aroha@example.co.nz", "Aroha");
        await Client.PostAsync($"/api/technicians/{zara}/deactivate", null);

        var list = (await ReadJsonAsync(await Client.GetAsync("/api/technicians"))).EnumerateArray().ToList();

        Assert.Equal(new[] { "Aroha", "Zara" }, list.Select(t => t.GetProperty("displayName").GetString()));
        Assert.Equal(new[] { true, false }, list.Select(t => t.GetProperty("isActive").GetBoolean()));
    }

    [Fact]
    public async Task Get_UnknownTechnician_Returns404()
    {
        var response = await Client.GetAsync($"/api/technicians/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---- details --------------------------------------------------------------------------

    [Fact]
    public async Task UpdateDetails_ChangesNameAndPhone_AndAuditsOnlyTheFieldNames()
    {
        var (id, _) = await CreateTechnicianAsync();

        var response = await Client.PutAsJsonAsync($"/api/technicians/{id}", new { displayName = "Tama Ngata", phone = "09 555 0000" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var technician = await ReadJsonAsync(response);
        Assert.Equal("Tama Ngata", technician.GetProperty("displayName").GetString());
        Assert.Equal("09 555 0000", technician.GetProperty("phone").GetString());

        var auditEvent = (await GetAuditEventsAsync()).Last();
        Assert.Equal(AuditAction.TechnicianDetailsChanged, auditEvent.Action);
        Assert.Equal(new[] { "DisplayName", "Phone" }, Fields(auditEvent));
        Assert.DoesNotContain("Ngata", auditEvent.Details);
    }

    [Fact]
    public async Task UpdateDetails_NothingChanged_WritesNoAuditEvent()
    {
        var (id, _) = await CreateTechnicianAsync(displayName: "Tama Technician", phone: "021 555 0101");

        var response = await Client.PutAsJsonAsync($"/api/technicians/{id}", new { displayName = "Tama Technician ", phone = "021 555 0101" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(await GetAuditEventsAsync());
    }

    [Fact]
    public async Task UpdateDetails_InvalidPhone_Returns400_AndChangesNothing()
    {
        var (id, _) = await CreateTechnicianAsync(displayName: "Tama Technician");

        var response = await Client.PutAsJsonAsync($"/api/technicians/{id}", new { displayName = "New Name", phone = "call me" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Tama Technician", (await GetTechnicianAsync(id)).GetProperty("displayName").GetString());
        Assert.Single(await GetAuditEventsAsync());
    }

    // ---- skills -----------------------------------------------------------------------------

    [Fact]
    public async Task SetSkills_ReplacesTheSkills_AndAuditsAddedAndRemoved()
    {
        var (id, _) = await CreateTechnicianAsync();
        await Client.PutAsJsonAsync($"/api/technicians/{id}/skills", new { serviceCategoryIds = PlumbingCategoryIds[..2] });

        var response = await Client.PutAsJsonAsync(
            $"/api/technicians/{id}/skills", new { serviceCategoryIds = new[] { PlumbingCategoryIds[1], PlumbingCategoryIds[2] } });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(PlumbingCategoryIds[1..3], SkillIds(await ReadJsonAsync(response)));

        var auditEvent = (await GetAuditEventsAsync()).Last();
        Assert.Equal(AuditAction.TechnicianSkillsChanged, auditEvent.Action);
        var details = JsonDocument.Parse(auditEvent.Details!).RootElement;
        Assert.Equal(new[] { PlumbingCategoryIds[2] }, details.GetProperty("added").EnumerateArray().Select(e => e.GetGuid()));
        Assert.Equal(new[] { PlumbingCategoryIds[0] }, details.GetProperty("removed").EnumerateArray().Select(e => e.GetGuid()));
    }

    [Fact]
    public async Task SetSkills_UnknownCategory_Returns404_AndChangesNothing()
    {
        var (id, _) = await CreateTechnicianAsync();

        var response = await Client.PutAsJsonAsync(
            $"/api/technicians/{id}/skills", new { serviceCategoryIds = new[] { PlumbingCategoryIds[0], Guid.NewGuid() } });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(SkillIds(await GetTechnicianAsync(id)));
        Assert.Single(await GetAuditEventsAsync());
    }

    [Fact]
    public async Task SetSkills_InactiveCategory_Returns400()
    {
        var (id, _) = await CreateTechnicianAsync();
        await using (var scope = Database.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.ServiceCategories.SingleAsync(c => c.Id == PlumbingCategoryIds[0])).Deactivate();
            await db.SaveChangesAsync();
        }

        var response = await Client.PutAsJsonAsync($"/api/technicians/{id}/skills", new { serviceCategoryIds = new[] { PlumbingCategoryIds[0] } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Single(await GetAuditEventsAsync());
    }

    [Fact]
    public async Task SetSkills_TwoEditsAtTheSameTime_BothSucceed_BecauseTheTechnicianRowIsLocked()
    {
        var (id, _) = await CreateTechnicianAsync();

        // Without the row lock, both edits would try to insert the same skill rows and one would fail.
        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ =>
            Client.PutAsJsonAsync($"/api/technicians/{id}/skills", new { serviceCategoryIds = PlumbingCategoryIds })));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(PlumbingCategoryIds, SkillIds(await GetTechnicianAsync(id)));
        // Only the first edit changed anything.
        Assert.Single(await GetAuditEventsAsync(), e => e.Action == AuditAction.TechnicianSkillsChanged);
    }

    // ---- working hours ---------------------------------------------------------------------

    [Fact]
    public async Task SetWorkingHours_ReplacesTheHours_AndAuditsBeforeAndAfter()
    {
        var (id, _) = await CreateTechnicianAsync();

        var response = await Client.PutAsJsonAsync($"/api/technicians/{id}/working-hours", new
        {
            days = new[]
            {
                new { dayOfWeek = "Saturday", startTime = "09:00", endTime = "12:00" },
                new { dayOfWeek = "Monday", startTime = "07:30", endTime = "15:30" }
            }
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var hours = (await ReadJsonAsync(response)).GetProperty("workingHours").EnumerateArray()
            .Select(h => (h.GetProperty("dayOfWeek").GetString()!, h.GetProperty("startTime").GetString()!, h.GetProperty("endTime").GetString()!));
        Assert.Equal(new[] { ("Monday", "07:30:00", "15:30:00"), ("Saturday", "09:00:00", "12:00:00") }, hours);

        var auditEvent = (await GetAuditEventsAsync()).Last();
        Assert.Equal(AuditAction.TechnicianWorkingHoursChanged, auditEvent.Action);
        var details = JsonDocument.Parse(auditEvent.Details!).RootElement;
        Assert.Equal(5, details.GetProperty("before").GetArrayLength());
        // jsonb stores object keys in its own order, so compare the values rather than the raw text.
        Assert.Equal(
            new[] { ("Monday", "07:30", "15:30"), ("Saturday", "09:00", "12:00") },
            details.GetProperty("after").EnumerateArray().Select(h =>
                (h.GetProperty("day").GetString()!, h.GetProperty("start").GetString()!, h.GetProperty("end").GetString()!)));
    }

    [Fact]
    public async Task SetWorkingHours_TwoBlocksOnOneDay_Returns400_AndKeepsTheHours()
    {
        var (id, _) = await CreateTechnicianAsync();

        var response = await Client.PutAsJsonAsync($"/api/technicians/{id}/working-hours", new
        {
            days = new[]
            {
                new { dayOfWeek = "Monday", startTime = "07:00", endTime = "11:00" },
                new { dayOfWeek = "Monday", startTime = "12:00", endTime = "16:00" }
            }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(5, (await GetTechnicianAsync(id)).GetProperty("workingHours").GetArrayLength());
        Assert.Single(await GetAuditEventsAsync());
    }

    [Fact]
    public async Task SetWorkingHours_UnknownDayName_Returns400()
    {
        var (id, _) = await CreateTechnicianAsync();

        var response = await Client.PutAsJsonAsync($"/api/technicians/{id}/working-hours", new
        {
            days = new[] { new { dayOfWeek = "Funday", startTime = "07:00", endTime = "11:00" } }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- time off --------------------------------------------------------------------------

    [Fact]
    public async Task TimeOff_AddAndRemove_AreAudited_WithTheTimeRangeButNeverTheReason()
    {
        var (id, _) = await CreateTechnicianAsync();
        var start = DateTimeOffset.UtcNow.AddDays(3);
        start = new DateTimeOffset(start.Year, start.Month, start.Day, 19, 0, 0, TimeSpan.Zero);

        var added = await Client.PostAsJsonAsync(
            $"/api/technicians/{id}/time-off", new { start, end = start.AddHours(8), reason = "Specialist appointment" });

        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        var timeOffId = (await ReadJsonAsync(added)).GetProperty("id").GetGuid();
        var listed = Assert.Single((await GetTechnicianAsync(id)).GetProperty("timeOff").EnumerateArray());
        Assert.Equal("Specialist appointment", listed.GetProperty("reason").GetString());

        var removed = await Client.DeleteAsync($"/api/technicians/{id}/time-off/{timeOffId}");

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Empty((await GetTechnicianAsync(id)).GetProperty("timeOff").EnumerateArray());

        var events = (await GetAuditEventsAsync()).Skip(1).ToList();
        Assert.Equal(new[] { AuditAction.TechnicianTimeOffAdded, AuditAction.TechnicianTimeOffRemoved }, events.Select(e => e.Action));
        Assert.All(events, e =>
        {
            var details = JsonDocument.Parse(e.Details!).RootElement;
            Assert.Equal(start.UtcDateTime, details.GetProperty("startUtc").GetDateTime().ToUniversalTime());
            Assert.Equal(start.AddHours(8).UtcDateTime, details.GetProperty("endUtc").GetDateTime().ToUniversalTime());
            Assert.DoesNotContain("Specialist", e.Details);
            Assert.DoesNotContain("reason", e.Details, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public async Task TimeOff_EntirelyInThePast_Returns400_AndIsNotAudited()
    {
        var (id, _) = await CreateTechnicianAsync();
        var start = DateTimeOffset.UtcNow.AddDays(-2);

        var response = await Client.PostAsJsonAsync($"/api/technicians/{id}/time-off", new { start, end = start.AddHours(1), reason = "Leave" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Single(await GetAuditEventsAsync());
    }

    [Fact]
    public async Task TimeOff_RemovingAnUnknownEntry_Returns404()
    {
        var (id, _) = await CreateTechnicianAsync();

        var response = await Client.DeleteAsync($"/api/technicians/{id}/time-off/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Single(await GetAuditEventsAsync());
    }

    // ---- deactivating ------------------------------------------------------------------------

    [Fact]
    public async Task Deactivated_TechnicianGetsTheGenericSignInFailure_AndCanSignInAgainAfterReactivation()
    {
        var (id, temporaryPassword) = await CreateTechnicianAsync();

        var deactivated = await Client.PostAsync($"/api/technicians/{id}/deactivate", null);
        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);
        Assert.False((await ReadJsonAsync(deactivated)).GetProperty("isActive").GetBoolean());

        var (technician, antiforgery) = CreateBrowserClient();
        var refused = await SignInAsync(technician, antiforgery, TechEmail, temporaryPassword);
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        Assert.Equal(AuthController.SignInFailedMessage, await ReadProblemDetailAsync(refused));

        var reactivated = await Client.PostAsync($"/api/technicians/{id}/reactivate", null);
        Assert.Equal(HttpStatusCode.OK, reactivated.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(technician, antiforgery, TechEmail, temporaryPassword)).StatusCode);

        Assert.Equal(
            new[] { AuditAction.TechnicianAccountCreated, AuditAction.TechnicianDeactivated, AuditAction.TechnicianReactivated },
            (await GetAuditEventsAsync()).Select(e => e.Action));
    }

    [Fact]
    public async Task Deactivate_EndsTheTechniciansExistingSessionsWithin5Minutes()
    {
        var (id, temporaryPassword) = await CreateTechnicianAsync();
        var clock = new AdjustableTimeProvider(DateTimeOffset.UtcNow);
        var (factory, technician, antiforgery) = CreateApiWithClock(clock);
        await using var _ = factory;
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(technician, antiforgery, TechEmail, temporaryPassword)).StatusCode);

        await Client.PostAsync($"/api/technicians/{id}/deactivate", null);

        Assert.Equal(HttpStatusCode.OK, (await technician.GetAsync("/api/auth/me")).StatusCode);
        clock.Advance(TimeSpan.FromMinutes(6));
        Assert.Equal(HttpStatusCode.Unauthorized, (await technician.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Deactivate_AlreadyInactive_Returns400_AndIsNotAuditedTwice()
    {
        var (id, _) = await CreateTechnicianAsync();
        await Client.PostAsync($"/api/technicians/{id}/deactivate", null);

        var response = await Client.PostAsync($"/api/technicians/{id}/deactivate", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Single(await GetAuditEventsAsync(), e => e.Action == AuditAction.TechnicianDeactivated);
    }

    // ---- temporary passwords --------------------------------------------------------------------

    [Fact]
    public async Task IssueTemporaryPassword_ReplacesThePassword_ClearsLockout_AndRequiresAChange()
    {
        var (id, firstPassword) = await CreateTechnicianAsync();
        var (technician, antiforgery) = CreateBrowserClient();

        // Five wrong passwords lock the account.
        for (var i = 0; i < 5; i++)
        {
            await SignInAsync(technician, antiforgery, TechEmail, "Wrong-Password-1");
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync(technician, antiforgery, TechEmail, firstPassword)).StatusCode);

        var response = await Client.PostAsync($"/api/technicians/{id}/temporary-password", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        var newPassword = (await ReadJsonAsync(response)).GetProperty("temporaryPassword").GetString()!;
        Assert.Equal(16, newPassword.Length);
        Assert.NotEqual(firstPassword, newPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync(technician, antiforgery, TechEmail, firstPassword)).StatusCode);
        var signedIn = await SignInAsync(technician, antiforgery, TechEmail, newPassword);
        Assert.Equal(HttpStatusCode.OK, signedIn.StatusCode);
        Assert.True((await ReadJsonAsync(signedIn)).GetProperty("passwordChangeRequired").GetBoolean());

        var auditEvent = (await GetAuditEventsAsync()).Last();
        Assert.Equal(
            (AuditTargetType.Technician, id, AuditAction.TemporaryPasswordIssued, AdminUserId, (string?)null),
            (auditEvent.TargetType, auditEvent.TargetId, auditEvent.Action, auditEvent.ActorUserId, auditEvent.Details));
    }

    [Fact]
    public async Task IssueTemporaryPassword_EndsTheTechniciansExistingSessionsWithin5Minutes()
    {
        var (id, temporaryPassword) = await CreateTechnicianAsync();
        var clock = new AdjustableTimeProvider(DateTimeOffset.UtcNow);
        var (factory, technician, antiforgery) = CreateApiWithClock(clock);
        await using var _ = factory;
        await SignInAsync(technician, antiforgery, TechEmail, temporaryPassword);

        await Client.PostAsync($"/api/technicians/{id}/temporary-password", null);

        clock.Advance(TimeSpan.FromMinutes(6));
        Assert.Equal(HttpStatusCode.Unauthorized, (await technician.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task IssueTemporaryPassword_InactiveTechnician_Returns409_AndKeepsThePassword()
    {
        var (id, temporaryPassword) = await CreateTechnicianAsync();
        await Client.PostAsync($"/api/technicians/{id}/deactivate", null);

        var response = await Client.PostAsync($"/api/technicians/{id}/temporary-password", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Reactivate the technician before issuing a temporary password.", await ReadProblemDetailAsync(response));
        Assert.DoesNotContain(await GetAuditEventsAsync(), e => e.Action == AuditAction.TemporaryPasswordIssued);

        await Client.PostAsync($"/api/technicians/{id}/reactivate", null);
        var (technician, antiforgery) = CreateBrowserClient();
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(technician, antiforgery, TechEmail, temporaryPassword)).StatusCode);
    }

    [Fact]
    public async Task Passwords_NeverAppearInLogsOrAuditEvents()
    {
        var logs = new CapturingLoggerProvider();
        await using var factory = Factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging =>
        {
            logging.AddProvider(logs);
            logging.AddFilter<CapturingLoggerProvider>(category: null, LogLevel.Trace);
        }));
        var antiforgery = new AntiforgeryHeaderHandler();
        var admin = factory.CreateDefaultClient(
            new Uri("https://localhost"), antiforgery, new CookieContainerHandler());
        await SignInAsync(admin, antiforgery, SignedInAdministratorEmail, TestUsers.Password);

        // Create, regenerate, then sign in and change the password (including a rejected attempt).
        var created = await ReadJsonAsync(await admin.PostAsJsonAsync("/api/technicians", new { email = TechEmail, displayName = "Tama" }));
        var id = created.GetProperty("technician").GetProperty("id").GetGuid();
        var first = created.GetProperty("temporaryPassword").GetString()!;
        var second = (await ReadJsonAsync(await admin.PostAsync($"/api/technicians/{id}/temporary-password", null)))
            .GetProperty("temporaryPassword").GetString()!;

        var techAntiforgery = new AntiforgeryHeaderHandler();
        var technician = factory.CreateDefaultClient(
            new Uri("https://localhost"), techAntiforgery, new CookieContainerHandler());
        await SignInAsync(technician, techAntiforgery, TechEmail, second);
        const string rejected = "tooshort";
        const string chosen = "My-Own-Password-77";
        await technician.PostAsJsonAsync("/api/auth/change-password", new { currentPassword = second, newPassword = rejected });
        var changed = await technician.PostAsJsonAsync("/api/auth/change-password", new { currentPassword = second, newPassword = chosen });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);

        var allLogs = string.Join("\n", logs.Messages);
        Assert.Contains("changed their password", allLogs); // the capture really is working
        var audit = string.Join("\n", (await GetAuditEventsAsync()).Select(e => e.Details));
        foreach (var secret in new[] { first, second, rejected, chosen, TestUsers.Password })
        {
            var leaks = logs.Messages.Where(m => m.Contains(secret, StringComparison.Ordinal)).ToList();
            Assert.True(leaks.Count == 0, $"A password was found in the logs:\n{string.Join("\n", leaks)}");
            Assert.DoesNotContain(secret, audit);
        }
    }

    private static IEnumerable<string> Fields(AuditEvent auditEvent) =>
        JsonDocument.Parse(auditEvent.Details!).RootElement.GetProperty("fields").EnumerateArray().Select(e => e.GetString()!);
}
