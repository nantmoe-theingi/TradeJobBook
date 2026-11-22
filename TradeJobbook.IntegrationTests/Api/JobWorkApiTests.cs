using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.Domain.Audit;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Infrastructure.Persistence;
using TradeJobbook.Infrastructure.Persistence.Seed;
using TradeJobbook.IntegrationTests.Support;

namespace TradeJobbook.IntegrationTests.Api;

/// <summary>
/// Scenario 3, step 2: the technician starts a job, records labour, materials and notes, and completes it or marks it as
/// needing another visit.
/// </summary>
/// <remarks>
/// Technicians use an API host whose clock starts at 08:00 NZ on a future Monday and is moved forward by the test; the
/// office uses the normal host to set up and schedule the job (for 09:00–10:00).
/// </remarks>
[Collection(PostgresCollection.Name)]
// Re-declares IAsyncLifetime so xUnit calls this class's InitializeAsync and DisposeAsync (which call the base ones).
public sealed class JobWorkApiTests : ApiTestBase, IAsyncLifetime
{
    private const string OwnPassword = "Tech-Own-Password-26";

    private static readonly DateOnly Monday = NzTime.NextMonday();
    private static readonly DateTimeOffset NineAm = NzTime.At(Monday, 9);

    private AdjustableTimeProvider _clock = null!;
    private WebApplicationFactory<Program> _technicianHost = null!;
    private readonly List<HttpClient> _technicianClients = new();

    public JobWorkApiTests(PostgresFixture postgres) : base(postgres)
    {
    }

    public new async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _clock = new AdjustableTimeProvider(NzTime.At(Monday, 8));
        _technicianHost = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(_clock)));
    }

    public new async Task DisposeAsync()
    {
        foreach (var client in _technicianClients) client.Dispose();
        await _technicianHost.DisposeAsync();
        await base.DisposeAsync();
    }

    // ---- helpers --------------------------------------------------------------

    /// <summary>A technician (Blocked drain skill), signed in on the technician host with their own password.</summary>
    private async Task<(Guid Id, HttpClient Client)> TechnicianAsync(string name)
    {
        var email = $"{name.ToLowerInvariant()}@example.co.nz";
        var (id, temporaryPassword) = await CreateTechnicianAsync(email, name);
        await Client.PutAsJsonAsync($"/api/technicians/{id}/skills", new { serviceCategoryIds = new[] { ServiceCategorySeed.BlockedDrain.Id } });

        var antiforgery = new AntiforgeryHeaderHandler();
        var client = _technicianHost.CreateDefaultClient(new Uri("https://localhost"), antiforgery, new CookieContainerHandler());
        _technicianClients.Add(client);
        await SignInAsync(client, antiforgery, email, temporaryPassword);
        Assert.Equal(HttpStatusCode.OK,
            (await client.PostAsJsonAsync("/api/auth/change-password", new { currentPassword = temporaryPassword, newPassword = OwnPassword })).StatusCode);
        return (id, client);
    }

    /// <summary>Converts a new request and books it for the technician (09:00 unless stated). Returns the IDs.</summary>
    private async Task<(Guid WorkOrderId, Guid AppointmentId)> BookAsync(Guid technicianId, DateTimeOffset? start = null)
    {
        var requestId = await CreateServiceRequestAsync();
        await Client.PostAsJsonAsync($"/api/service-requests/{requestId}/review", new { });
        var workOrderId = (await ReadJsonAsync(await Client.PostAsJsonAsync($"/api/service-requests/{requestId}/convert", new { }))).GetProperty("id").GetGuid();
        var scheduled = await Client.PostAsJsonAsync($"/api/work-orders/{workOrderId}/appointment", new { technicianId, start = start ?? NineAm });
        Assert.True(scheduled.StatusCode == HttpStatusCode.OK, await scheduled.Content.ReadAsStringAsync());
        return (workOrderId, (await ReadJsonAsync(scheduled)).GetProperty("appointment").GetProperty("id").GetGuid());
    }

    /// <summary>Moves the technicians' clock forward, keeping their sessions active as real use would.</summary>
    private async Task AdvanceToAsync(DateTimeOffset target)
    {
        while (_clock.GetUtcNow() < target)
        {
            var step = target - _clock.GetUtcNow();
            _clock.Advance(step < TimeSpan.FromMinutes(20) ? step : TimeSpan.FromMinutes(20));
            foreach (var client in _technicianClients)
            {
                await client.GetAsync("/api/auth/me");
            }
        }
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string url, object? body = null) =>
        client.PostAsJsonAsync(url, body ?? new { });

    private static async Task<JsonElement> OkJsonAsync(HttpResponseMessage response)
    {
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await ReadJsonAsync(response);
    }

    private static string Iso(DateTimeOffset time) => time.ToString("O");

    private async Task<List<AuditEvent>> WorkOrderAuditAsync(Guid workOrderId) =>
        (await GetAuditEventsAsync()).Where(e => e.TargetId == workOrderId).ToList();

    // ---- start ------------------------------------------------------------------

    [Fact]
    public async Task Start_BeforeTheAppointmentTime_Returns409_AndWorksFromTheStartTime()
    {
        var (techId, tech) = await TechnicianAsync("Zoe");
        var (workOrderId, appointmentId) = await BookAsync(techId);

        var early = await PostAsync(tech, $"/api/me/appointments/{appointmentId}/start");
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Equal("This can only be done at or after the appointment's start time.", await ReadProblemDetailAsync(early));

        await AdvanceToAsync(NineAm);
        var started = await OkJsonAsync(await PostAsync(tech, $"/api/me/appointments/{appointmentId}/start"));

        Assert.Equal(("InProgress", "Scheduled"), (started.GetProperty("workOrderStatus").GetString(), started.GetProperty("appointmentStatus").GetString()));
        var workOrder = await ReadJsonAsync(await Client.GetAsync($"/api/work-orders/{workOrderId}"));
        Assert.Equal("InProgress", workOrder.GetProperty("status").GetString());
        var change = workOrder.GetProperty("statusHistory").EnumerateArray().Last();
        Assert.Equal(("Scheduled", "InProgress", "Zoe"),
            (change.GetProperty("fromStatus").GetString(), change.GetProperty("toStatus").GetString(), change.GetProperty("changedByName").GetString()));
    }

    [Fact]
    public async Task OnlyTheAssignedTechnician_CanAct()
    {
        var (techId, _) = await TechnicianAsync("Zoe");
        var (_, other) = await TechnicianAsync("Ana");
        var (_, appointmentId) = await BookAsync(techId);
        await AdvanceToAsync(NineAm);
        var (anonymous, _) = CreateBrowserClient();

        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(other, $"/api/me/appointments/{appointmentId}/start")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/me/appointments/{appointmentId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(Client, $"/api/me/appointments/{appointmentId}/start")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(anonymous, $"/api/me/appointments/{appointmentId}/start")).StatusCode);
    }

    [Fact]
    public async Task TwoStartsAtOnce_ExactlyOneSucceeds()
    {
        var (techId, tech) = await TechnicianAsync("Zoe");
        var (_, appointmentId) = await BookAsync(techId);
        await AdvanceToAsync(NineAm);

        var responses = await Task.WhenAll(
            PostAsync(tech, $"/api/me/appointments/{appointmentId}/start"),
            PostAsync(tech, $"/api/me/appointments/{appointmentId}/start"));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
    }

    // ---- needs another visit -------------------------------------------------------

    [Fact]
    public async Task NeedsAnotherVisit_FromScheduled_IsANoAccessVisit_PutsTheJobOnHold_AndEndsTheVisit()
    {
        var (techId, tech) = await TechnicianAsync("Zoe");
        var (workOrderId, appointmentId) = await BookAsync(techId);

        Assert.Equal(HttpStatusCode.Conflict,
            (await PostAsync(tech, $"/api/me/appointments/{appointmentId}/needs-another-visit", new { reason = "No access" })).StatusCode);

        await AdvanceToAsync(NineAm.AddMinutes(10));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await PostAsync(tech, $"/api/me/appointments/{appointmentId}/needs-another-visit", new { reason = " " })).StatusCode);
        var job = await OkJsonAsync(await PostAsync(tech, $"/api/me/appointments/{appointmentId}/needs-another-visit",
            new { reason = "No access: gate locked" }));

        Assert.Equal(("Completed", "NeedsAnotherVisit", "No access: gate locked", "OnHold"),
            (job.GetProperty("appointmentStatus").GetString(), job.GetProperty("outcome").GetString(),
                job.GetProperty("outcomeReason").GetString(), job.GetProperty("workOrderStatus").GetString()));

        var workOrder = await ReadJsonAsync(await Client.GetAsync($"/api/work-orders/{workOrderId}"));
        Assert.Equal("OnHold", workOrder.GetProperty("status").GetString());
        var change = workOrder.GetProperty("statusHistory").EnumerateArray().Last();
        Assert.Equal(("Scheduled", "OnHold", "No access: gate locked"),
            (change.GetProperty("fromStatus").GetString(), change.GetProperty("toStatus").GetString(), change.GetProperty("note").GetString()));

        // The visit is over: nothing more can be done on it, but it stays in My jobs as a completed visit.
        var note = await PostAsync(tech, $"/api/me/appointments/{appointmentId}/notes", new { text = "Late note" });
        Assert.Equal(HttpStatusCode.Conflict, note.StatusCode);
        Assert.Equal("This visit is no longer scheduled. Reload your jobs.", await ReadProblemDetailAsync(note));
        var listed = Assert.Single((await ReadJsonAsync(await tech.GetAsync($"/api/me/appointments?from={Monday:yyyy-MM-dd}&to={Monday:yyyy-MM-dd}")))
            .GetProperty("jobs").EnumerateArray());
        Assert.Equal(("Completed", "NeedsAnotherVisit"), (listed.GetProperty("appointmentStatus").GetString(), listed.GetProperty("outcome").GetString()));
    }

    // ---- the full job -----------------------------------------------------------------

    [Fact]
    public async Task AFullJob_StartRecordAndComplete()
    {
        var (techId, tech) = await TechnicianAsync("Zoe");
        var (workOrderId, appointmentId) = await BookAsync(techId);
        var url = $"/api/me/appointments/{appointmentId}";

        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(tech, $"{url}/labour", new { start = Iso(NineAm), end = Iso(NineAm.AddMinutes(10)) })).StatusCode);

        await AdvanceToAsync(NineAm);
        await OkJsonAsync(await PostAsync(tech, $"{url}/start"));
        await AdvanceToAsync(NineAm.AddMinutes(45));

        var noLabour = await PostAsync(tech, $"{url}/complete", new { summary = "Done" });
        Assert.Equal(HttpStatusCode.BadRequest, noLabour.StatusCode);
        Assert.Equal("Record at least one labour entry before completing the job.", await ReadProblemDetailAsync(noLabour));

        await OkJsonAsync(await PostAsync(tech, $"{url}/labour", new { start = Iso(NineAm), end = Iso(NineAm.AddMinutes(40)), note = "Cleared the drain" }));
        await OkJsonAsync(await PostAsync(tech, $"{url}/materials", new { description = "40 mm trap", quantity = 1, unit = "each" }));
        var recorded = await OkJsonAsync(await PostAsync(tech, $"{url}/notes", new { text = "Roots in the drain" }));

        var labour = Assert.Single(recorded.GetProperty("labour").EnumerateArray());
        Assert.Equal(("Cleared the drain", "Zoe", true),
            (labour.GetProperty("note").GetString(), labour.GetProperty("recordedByName").GetString(), labour.GetProperty("isOwn").GetBoolean()));
        Assert.Equal(NineAm.AddMinutes(40).UtcDateTime, labour.GetProperty("endUtc").GetDateTime().ToUniversalTime());
        var material = Assert.Single(recorded.GetProperty("materials").EnumerateArray());
        Assert.Equal(("40 mm trap", 1m, "each"), (material.GetProperty("description").GetString(), material.GetProperty("quantity").GetDecimal(), material.GetProperty("unit").GetString()));
        Assert.Equal("Roots in the drain", Assert.Single(recorded.GetProperty("notes").EnumerateArray()).GetProperty("text").GetString());

        var completed = await OkJsonAsync(await PostAsync(tech, $"{url}/complete", new { summary = "Replaced the trap and cleared the drain" }));

        Assert.Equal(("Completed", "Completed", "JobCompleted", "Replaced the trap and cleared the drain"),
            (completed.GetProperty("workOrderStatus").GetString(), completed.GetProperty("appointmentStatus").GetString(),
                completed.GetProperty("outcome").GetString(), completed.GetProperty("completionSummary").GetString()));
        Assert.Equal("Completed", (await ReadJsonAsync(await Client.GetAsync($"/api/work-orders/{workOrderId}"))).GetProperty("status").GetString());

        var late = await PostAsync(tech, $"{url}/notes", new { text = "Late note" });
        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);
        Assert.Equal("This job is completed and can't be changed.", await ReadProblemDetailAsync(late));

        // Additions aren't audited.
        Assert.Empty(await WorkOrderAuditAsync(workOrderId));
    }

    [Theory]
    [InlineData(-30, 10)]  // ends in the future
    [InlineData(-20, -30)] // ends before it starts
    [InlineData(-790, -10)] // longer than 12 hours
    public async Task Labour_InvalidTimes_Return400(int startMinutes, int endMinutes)
    {
        var (techId, tech) = await TechnicianAsync("Zoe");
        var (_, appointmentId) = await BookAsync(techId);
        await AdvanceToAsync(NineAm);
        await OkJsonAsync(await PostAsync(tech, $"/api/me/appointments/{appointmentId}/start"));
        var now = _clock.GetUtcNow();

        var response = await PostAsync(tech, $"/api/me/appointments/{appointmentId}/labour",
            new { start = Iso(now.AddMinutes(startMinutes)), end = Iso(now.AddMinutes(endMinutes)) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(0, "each")]
    [InlineData(1.005, "each")]
    [InlineData(1, "")]
    public async Task Material_InvalidValues_Return400(double quantity, string unit)
    {
        var (techId, tech) = await TechnicianAsync("Zoe");
        var (_, appointmentId) = await BookAsync(techId);
        await AdvanceToAsync(NineAm);
        await OkJsonAsync(await PostAsync(tech, $"/api/me/appointments/{appointmentId}/start"));

        var response = await PostAsync(tech, $"/api/me/appointments/{appointmentId}/materials",
            new { description = "Copper pipe", quantity = (decimal)quantity, unit });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Notes_HaveNoChangeOrDeleteEndpoint()
    {
        var (techId, tech) = await TechnicianAsync("Zoe");
        var (_, appointmentId) = await BookAsync(techId);
        await AdvanceToAsync(NineAm);
        await OkJsonAsync(await PostAsync(tech, $"/api/me/appointments/{appointmentId}/start"));
        var noteId = Assert.Single((await OkJsonAsync(await PostAsync(tech, $"/api/me/appointments/{appointmentId}/notes", new { text = "First" })))
            .GetProperty("notes").EnumerateArray()).GetProperty("id").GetGuid();

        var put = await tech.PutAsJsonAsync($"/api/me/appointments/{appointmentId}/notes/{noteId}", new { text = "Changed" });
        var delete = await tech.DeleteAsync($"/api/me/appointments/{appointmentId}/notes/{noteId}");

        Assert.False(put.IsSuccessStatusCode);
        Assert.False(delete.IsSuccessStatusCode);
        Assert.Equal("First", Assert.Single((await ReadJsonAsync(await tech.GetAsync($"/api/me/appointments/{appointmentId}")))
            .GetProperty("notes").EnumerateArray()).GetProperty("text").GetString());
    }

    // ---- changes, deletions and audit -------------------------------------------------

    [Fact]
    public async Task ChangesAndDeletions_AreAudited_WithoutAnyText()
    {
        var (techId, tech) = await TechnicianAsync("Zoe");
        var (workOrderId, appointmentId) = await BookAsync(techId);
        var url = $"/api/me/appointments/{appointmentId}";
        await AdvanceToAsync(NineAm);
        await OkJsonAsync(await PostAsync(tech, $"{url}/start"));
        await AdvanceToAsync(NineAm.AddMinutes(50));
        var added = await OkJsonAsync(await PostAsync(tech, $"{url}/labour", new { start = Iso(NineAm), end = Iso(NineAm.AddMinutes(30)), note = "Secret note" }));
        var labourId = added.GetProperty("labour")[0].GetProperty("id").GetGuid();
        var materialId = (await OkJsonAsync(await PostAsync(tech, $"{url}/materials", new { description = "Secret pipe", quantity = 2, unit = "m" })))
            .GetProperty("materials")[0].GetProperty("id").GetGuid();

        // A change that changes nothing isn't audited; a real change and a deletion each write one row.
        await OkJsonAsync(await tech.PutAsJsonAsync($"{url}/labour/{labourId}", new { start = Iso(NineAm), end = Iso(NineAm.AddMinutes(30)), note = "Secret note" }));
        await OkJsonAsync(await tech.PutAsJsonAsync($"{url}/labour/{labourId}", new { start = Iso(NineAm.AddMinutes(-10)), end = Iso(NineAm.AddMinutes(30)), note = "Secret note" }));
        await OkJsonAsync(await tech.PutAsJsonAsync($"{url}/materials/{materialId}", new { description = "Secret pipe", quantity = 2.5, unit = "m" }));
        await OkJsonAsync(await tech.DeleteAsync($"{url}/materials/{materialId}"));
        await OkJsonAsync(await tech.DeleteAsync($"{url}/labour/{labourId}"));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await tech.PutAsJsonAsync($"{url}/labour/{Guid.NewGuid()}", new { start = Iso(NineAm) })).StatusCode); // missing end

        var audit = await WorkOrderAuditAsync(workOrderId);
        var zoeUserId = await UserIdOfAsync("zoe@example.co.nz");
        // Exactly one row per change or deletion (they share the frozen clock's time, so compare as a set).
        Assert.Equal(
            new[] { AuditAction.LabourEntryChanged, AuditAction.LabourEntryDeleted, AuditAction.MaterialUsageChanged, AuditAction.MaterialUsageDeleted },
            audit.Select(e => e.Action).Order());
        JsonElement DetailsOf(AuditAction action) => JsonDocument.Parse(audit.Single(e => e.Action == action).Details!).RootElement;
        Assert.All(audit, e =>
        {
            Assert.Equal((AuditTargetType.WorkOrder, zoeUserId), (e.TargetType, e.ActorUserId));
            Assert.DoesNotContain("Secret", e.Details);
        });

        var labourChange = DetailsOf(AuditAction.LabourEntryChanged);
        Assert.Equal(new[] { "Start" }, labourChange.GetProperty("fields").EnumerateArray().Select(f => f.GetString()));
        Assert.Equal(NineAm.UtcDateTime, labourChange.GetProperty("before").GetProperty("startUtc").GetDateTime().ToUniversalTime());
        Assert.Equal(NineAm.AddMinutes(-10).UtcDateTime, labourChange.GetProperty("after").GetProperty("startUtc").GetDateTime().ToUniversalTime());
        var materialChange = DetailsOf(AuditAction.MaterialUsageChanged);
        Assert.Equal((2m, 2.5m), (materialChange.GetProperty("before").GetProperty("quantity").GetDecimal(), materialChange.GetProperty("after").GetProperty("quantity").GetDecimal()));
        Assert.Equal(2.5m, DetailsOf(AuditAction.MaterialUsageDeleted).GetProperty("quantity").GetDecimal()); // its quantity when deleted
        Assert.Equal(NineAm.AddMinutes(-10).UtcDateTime, DetailsOf(AuditAction.LabourEntryDeleted).GetProperty("startUtc").GetDateTime().ToUniversalTime());
    }

    [Fact]
    public async Task ChangingAnUnknownRecord_Returns404()
    {
        var (techId, tech) = await TechnicianAsync("Zoe");
        var (_, appointmentId) = await BookAsync(techId);
        await AdvanceToAsync(NineAm);
        await OkJsonAsync(await PostAsync(tech, $"/api/me/appointments/{appointmentId}/start"));

        Assert.Equal(HttpStatusCode.NotFound, (await tech.DeleteAsync($"/api/me/appointments/{appointmentId}/labour/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await tech.DeleteAsync($"/api/me/appointments/{appointmentId}/materials/{Guid.NewGuid()}")).StatusCode);
    }

    // ---- several visits (decisions F and R2) ----------------------------------------------

    [Fact]
    public async Task ALaterVisitsTechnician_SeesEarlierRecords_ButTheEarlierTechnicianDoesntSeeLaterOnes()
    {
        var (zoeId, zoe) = await TechnicianAsync("Zoe");
        var (anaId, ana) = await TechnicianAsync("Ana");
        var (workOrderId, firstVisit) = await BookAsync(zoeId);

        await AdvanceToAsync(NineAm);
        await OkJsonAsync(await PostAsync(zoe, $"/api/me/appointments/{firstVisit}/start"));
        await AdvanceToAsync(NineAm.AddMinutes(30));
        var zoesLabourId = (await OkJsonAsync(await PostAsync(zoe, $"/api/me/appointments/{firstVisit}/labour", new { start = Iso(NineAm), end = Iso(NineAm.AddMinutes(30)) })))
            .GetProperty("labour")[0].GetProperty("id").GetGuid();
        await OkJsonAsync(await PostAsync(zoe, $"/api/me/appointments/{firstVisit}/needs-another-visit", new { reason = "Part on order" }));

        // The office books Ana for 13:00 (scheduling an on-hold work order through the API arrives in step 4).
        var secondVisit = await BookAnotherVisitDirectlyAsync(workOrderId, anaId, NzTime.At(Monday, 13));
        await AdvanceToAsync(NzTime.At(Monday, 13));

        var anasView = await OkJsonAsync(await PostAsync(ana, $"/api/me/appointments/{secondVisit}/start"));
        var earlierLabour = Assert.Single(anasView.GetProperty("labour").EnumerateArray());
        Assert.Equal(("Zoe", false), (earlierLabour.GetProperty("recordedByName").GetString(), earlierLabour.GetProperty("isOwn").GetBoolean()));
        var notOwn = await ana.DeleteAsync($"/api/me/appointments/{secondVisit}/labour/{zoesLabourId}");
        Assert.Equal(HttpStatusCode.Conflict, notOwn.StatusCode);
        Assert.Equal("You can only change or delete what you recorded yourself.", await ReadProblemDetailAsync(notOwn));

        await AdvanceToAsync(NzTime.At(Monday, 13, 45));
        await OkJsonAsync(await PostAsync(ana, $"/api/me/appointments/{secondVisit}/labour", new { start = Iso(NzTime.At(Monday, 13)), end = Iso(NzTime.At(Monday, 13, 40)) }));
        await OkJsonAsync(await PostAsync(ana, $"/api/me/appointments/{secondVisit}/notes", new { text = "Fitted the part" }));
        await OkJsonAsync(await PostAsync(ana, $"/api/me/appointments/{secondVisit}/complete", new { summary = "Fitted the new part" }));

        // Zoe's completed visit shows the job as she left it: on hold, with only the records up to her visit's end.
        var zoesView = await OkJsonAsync(await zoe.GetAsync($"/api/me/appointments/{firstVisit}"));
        Assert.Equal(("OnHold", "NeedsAnotherVisit"), (zoesView.GetProperty("workOrderStatus").GetString(), zoesView.GetProperty("outcome").GetString()));
        Assert.Equal(JsonValueKind.Null, zoesView.GetProperty("completionSummary").ValueKind);
        Assert.Equal(zoesLabourId, Assert.Single(zoesView.GetProperty("labour").EnumerateArray()).GetProperty("id").GetGuid());
        Assert.Empty(zoesView.GetProperty("notes").EnumerateArray());
        var zoesAction = await PostAsync(zoe, $"/api/me/appointments/{firstVisit}/notes", new { text = "x" });
        Assert.Equal("This visit is no longer scheduled. Reload your jobs.", await ReadProblemDetailAsync(zoesAction));

        Assert.Equal("Completed", (await ReadJsonAsync(await Client.GetAsync($"/api/work-orders/{workOrderId}"))).GetProperty("status").GetString());
    }

    /// <summary>Books another visit for an on-hold work order the way the scheduling service will in step 4.</summary>
    private async Task<Guid> BookAnotherVisitDirectlyAsync(Guid workOrderId, Guid technicianId, DateTimeOffset start)
    {
        await using var scope = Database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var adminId = await UserIdOfAsync(SignedInAdministratorEmail);
        var workOrder = await db.WorkOrders.SingleAsync(w => w.Id == workOrderId);
        var now = _clock.GetUtcNow().UtcDateTime;
        var appointment = Appointment.Schedule(workOrderId, technicianId, start.UtcDateTime, 60, adminId, now);
        workOrder.MarkScheduled(adminId, now);
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();
        return appointment.Id;
    }

    // ---- stale visits and office interactions --------------------------------------------

    [Fact]
    public async Task ARescheduledVisit_IsNoLongerCurrent_AndTheNewOneIsUsedInstead()
    {
        var (techId, tech) = await TechnicianAsync("Zoe");
        var (workOrderId, oldVisit) = await BookAsync(techId);
        var moved = await ReadJsonAsync(await Client.PutAsJsonAsync($"/api/work-orders/{workOrderId}/appointment",
            new { technicianId = techId, start = NzTime.At(Monday, 10) }));
        var newVisit = moved.GetProperty("appointment").GetProperty("id").GetGuid();

        await AdvanceToAsync(NzTime.At(Monday, 10));
        var stale = await PostAsync(tech, $"/api/me/appointments/{oldVisit}/start");

        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await tech.GetAsync($"/api/me/appointments/{oldVisit}")).StatusCode); // cancelled visits aren't jobs
        await OkJsonAsync(await PostAsync(tech, $"/api/me/appointments/{newVisit}/start"));
    }

    [Fact]
    public async Task TheOffice_CantRescheduleOrCancelAnInProgressJob()
    {
        var (techId, tech) = await TechnicianAsync("Zoe");
        var (workOrderId, appointmentId) = await BookAsync(techId);
        await AdvanceToAsync(NineAm);
        await OkJsonAsync(await PostAsync(tech, $"/api/me/appointments/{appointmentId}/start"));

        var reschedule = await Client.PutAsJsonAsync($"/api/work-orders/{workOrderId}/appointment", new { technicianId = techId, start = NzTime.At(Monday.AddDays(1), 9) });
        var cancel = await Client.PostAsJsonAsync($"/api/work-orders/{workOrderId}/appointment/cancel", new { reason = "Changed plans" });

        Assert.Equal(HttpStatusCode.Conflict, reschedule.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, cancel.StatusCode);
        Assert.Equal("InProgress", (await ReadJsonAsync(await Client.GetAsync($"/api/work-orders/{workOrderId}"))).GetProperty("status").GetString());
    }
}
