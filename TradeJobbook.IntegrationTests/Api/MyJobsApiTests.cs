using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TradeJobbook.Application.Common;
using TradeJobbook.Infrastructure.Persistence.Seed;
using TradeJobbook.IntegrationTests.Support;

namespace TradeJobbook.IntegrationTests.Api;

/// <summary>Scenario 2, step 6: a technician's own read-only My jobs.</summary>
[Collection(PostgresCollection.Name)]
public sealed class MyJobsApiTests : ApiTestBase
{
    private const string OwnPassword = "Tech-Own-Password-26";

    private static readonly DateOnly Monday = NzTime.NextMonday();

    public MyJobsApiTests(PostgresFixture postgres) : base(postgres)
    {
    }

    // ---- helpers --------------------------------------------------------------

    /// <summary>A technician with the Blocked drain skill, signed in with their own password, in their own client.</summary>
    private async Task<(Guid Id, HttpClient Client)> SignedInTechnicianAsync(string name)
    {
        var email = $"{name.ToLowerInvariant()}@example.co.nz";
        var (id, temporaryPassword) = await CreateTechnicianAsync(email, name);
        await Client.PutAsJsonAsync($"/api/technicians/{id}/skills", new { serviceCategoryIds = new[] { ServiceCategorySeed.BlockedDrain.Id } });

        var (client, antiforgery) = CreateBrowserClient();
        await SignInAsync(client, antiforgery, email, temporaryPassword);
        var changed = await client.PostAsJsonAsync("/api/auth/change-password", new { currentPassword = temporaryPassword, newPassword = OwnPassword });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        return (id, client);
    }

    /// <summary>Books a new work order for the technician and returns the appointment's ID.</summary>
    private async Task<Guid> BookAsync(Guid technicianId, DateTimeOffset start, string title = "Blocked sink")
    {
        var requestId = await CreateServiceRequestAsync();
        await Client.PostAsJsonAsync($"/api/service-requests/{requestId}/review", new { });
        var converted = await ReadJsonAsync(await Client.PostAsJsonAsync($"/api/service-requests/{requestId}/convert", new { title }));
        var scheduled = await Client.PostAsJsonAsync(
            $"/api/work-orders/{converted.GetProperty("id").GetGuid()}/appointment", new { technicianId, start });
        Assert.True(scheduled.StatusCode == HttpStatusCode.OK, await scheduled.Content.ReadAsStringAsync());
        return (await ReadJsonAsync(scheduled)).GetProperty("appointment").GetProperty("id").GetGuid();
    }

    private static async Task<List<JsonElement>> JobsAsync(HttpClient technician, string query = "")
    {
        var response = await technician.GetAsync($"/api/me/appointments{query}");
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await ReadJsonAsync(response)).GetProperty("jobs").EnumerateArray().ToList();
    }

    private static string Period(DateOnly from, DateOnly to) => $"?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}";

    // ---- listing ----------------------------------------------------------------

    [Fact]
    public async Task List_ShowsOnlyTheTechniciansOwnScheduledJobs_EarliestFirst_WithContactDetailsButNoEmail()
    {
        var (zoe, zoeClient) = await SignedInTechnicianAsync("Zoe");
        var (ana, _) = await SignedInTechnicianAsync("Ana");
        await BookAsync(zoe, NzTime.At(Monday, 14), "Afternoon job");
        await BookAsync(zoe, NzTime.At(Monday, 10), "Morning job");
        await BookAsync(ana, NzTime.At(Monday, 10), "Ana's job");

        var response = await zoeClient.GetAsync($"/api/me/appointments{Period(Monday, Monday)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
        var raw = await response.Content.ReadAsStringAsync();
        var jobs = (await ReadJsonAsync(response)).GetProperty("jobs").EnumerateArray().ToList();
        Assert.Equal(new[] { "Morning job", "Afternoon job" }, jobs.Select(j => j.GetProperty("title").GetString()));
        var first = jobs[0];
        Assert.Equal(("Jane Smith", "021 555 1234", "22 Queen Street, Auckland"),
            (first.GetProperty("customerName").GetString(), first.GetProperty("customerPhone").GetString(), first.GetProperty("propertyAddress").GetString()));
        Assert.Equal(("Plumbing", "Blocked drain", "High"),
            (first.GetProperty("tradeTypeName").GetString(), first.GetProperty("serviceCategoryName").GetString(), first.GetProperty("priority").GetString()));
        Assert.Equal(NzTime.At(Monday, 10).UtcDateTime, first.GetProperty("startUtc").GetDateTime().ToUniversalTime());
        Assert.DoesNotContain("email", raw, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task List_LeavesOutCancelledAppointments()
    {
        var (zoe, zoeClient) = await SignedInTechnicianAsync("Zoe");
        await BookAsync(zoe, NzTime.At(Monday, 10));
        var workOrderId = (await ReadJsonAsync(await Client.GetAsync("/api/work-orders"))).EnumerateArray().Single().GetProperty("id").GetGuid();
        await Client.PostAsJsonAsync($"/api/work-orders/{workOrderId}/appointment/cancel", new { reason = "Customer cancelled" });

        Assert.Empty(await JobsAsync(zoeClient, Period(Monday, Monday)));
    }

    [Fact]
    public async Task List_DefaultsToTodayAndTheNext13Days()
    {
        var (zoe, zoeClient) = await SignedInTechnicianAsync("Zoe");
        var inThreeWeeks = NzTime.NextMonday(extraWeeks: 2);
        await BookAsync(zoe, NzTime.At(inThreeWeeks, 10), "Later job");

        var response = await ReadJsonAsync(await zoeClient.GetAsync("/api/me/appointments"));

        Assert.Equal(NzTime.Today.ToString("yyyy-MM-dd"), response.GetProperty("from").GetString());
        Assert.Equal(NzTime.Today.AddDays(13).ToString("yyyy-MM-dd"), response.GetProperty("to").GetString());
        Assert.DoesNotContain(response.GetProperty("jobs").EnumerateArray(), j => j.GetProperty("title").GetString() == "Later job");
        Assert.Single(await JobsAsync(zoeClient, Period(inThreeWeeks, inThreeWeeks.AddDays(6))));
    }

    [Theory]
    [InlineData("?from=2030-01-10&to=2030-01-09")]   // ends before it starts
    [InlineData("?from=2030-01-01&to=2030-02-01")]   // 32 days
    [InlineData("?from=not-a-date")]
    public async Task List_InvalidPeriod_Returns400(string query)
    {
        var (_, zoeClient) = await SignedInTechnicianAsync("Zoe");

        Assert.Equal(HttpStatusCode.BadRequest, (await zoeClient.GetAsync($"/api/me/appointments{query}")).StatusCode);
    }

    [Fact]
    public async Task List_ForATechnicianAccountWithoutAProfile_IsEmpty()
    {
        var (technician, antiforgery) = CreateBrowserClient();
        await SignInAsNewUserAsync(technician, antiforgery, "no.profile@example.co.nz", Roles.Technician);

        Assert.Empty(await JobsAsync(technician));
    }

    // ---- one job ---------------------------------------------------------------------

    [Fact]
    public async Task Get_OwnJob_ReturnsItsDetails()
    {
        var (zoe, zoeClient) = await SignedInTechnicianAsync("Zoe");
        var appointmentId = await BookAsync(zoe, NzTime.At(Monday, 10));

        var response = await zoeClient.GetAsync($"/api/me/appointments/{appointmentId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
        var job = await ReadJsonAsync(response);
        Assert.Equal((appointmentId, "WO-000001", "Kitchen sink is blocked"),
            (job.GetProperty("appointmentId").GetGuid(), job.GetProperty("workOrderReferenceNumber").GetString(), job.GetProperty("description").GetString()));
    }

    [Fact]
    public async Task Get_AnotherTechniciansJob_Returns404_WithoutRevealingIt()
    {
        var (_, zoeClient) = await SignedInTechnicianAsync("Zoe");
        var (ana, _) = await SignedInTechnicianAsync("Ana");
        var anasAppointment = await BookAsync(ana, NzTime.At(Monday, 10));

        var response = await zoeClient.GetAsync($"/api/me/appointments/{anasAppointment}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await zoeClient.GetAsync($"/api/me/appointments/{Guid.NewGuid()}")).StatusCode);
    }

    // ---- access ------------------------------------------------------------------------

    [Theory]
    [InlineData("/api/me/appointments")]
    [InlineData("/api/me/appointments/00000000-0000-0000-0000-000000000001")]
    public async Task OfficeRoles_Get403_AndSignedOut_Gets401(string url)
    {
        var (owner, antiforgery) = CreateBrowserClient();
        await SignInAsNewUserAsync(owner, antiforgery, "owner@example.co.nz", Roles.BusinessOwner);
        var (anonymous, _) = CreateBrowserClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await Client.GetAsync(url)).StatusCode); // Administrator
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task ATechnicianWithATemporaryPassword_MustChangeItFirst()
    {
        var (_, temporaryPassword) = await CreateTechnicianAsync("new.tech@example.co.nz", "New Tech");
        var (technician, antiforgery) = CreateBrowserClient();
        await SignInAsync(technician, antiforgery, "new.tech@example.co.nz", temporaryPassword);

        Assert.Equal(HttpStatusCode.Forbidden, (await technician.GetAsync("/api/me/appointments")).StatusCode);
    }
}
