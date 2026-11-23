using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using TradeJobbook.Application.WorkOrders;
using TradeJobbook.IntegrationTests.Support;

namespace TradeJobbook.IntegrationTests.Api;

/// <summary>
/// Scenario 3, step 4: what the office sees and can do as jobs progress: Work done, visit outcomes, scheduling another
/// visit, the work order list and calendar, and profile edits blocked by a job in progress.
/// </summary>
/// <remarks>The technicians' clock and set-up are described on <see cref="TechnicianJobApiTestBase"/>.</remarks>
[Collection(PostgresCollection.Name)]
public sealed class OfficeJobProgressApiTests : TechnicianJobApiTestBase
{
    public OfficeJobProgressApiTests(PostgresFixture postgres) : base(postgres)
    {
    }

    // ---- helpers --------------------------------------------------------------

    private static readonly DateTimeOffset OnePm = NzTime.At(Monday, 13);

    private Task<JsonElement> WorkOrderAsync(Guid id) => OkJsonAsync(Client.GetAsync($"/api/work-orders/{id}"));

    private static async Task<JsonElement> OkJsonAsync(Task<HttpResponseMessage> request) => await OkJsonAsync(await request);

    private Task<HttpResponseMessage> EditAsync(JsonElement workOrder, string title) =>
        Client.PutAsJsonAsync($"/api/work-orders/{workOrder.GetProperty("id").GetGuid()}", new
        {
            tradeTypeId = workOrder.GetProperty("tradeType").GetProperty("id").GetGuid(),
            serviceCategoryId = workOrder.GetProperty("serviceCategory").GetProperty("id").GetGuid(),
            priority = workOrder.GetProperty("priority").GetString(),
            title,
            description = workOrder.GetProperty("description").GetString(),
            estimatedDurationMinutes = 60,
            rowVersion = workOrder.GetProperty("rowVersion").GetUInt32()
        });

    private static async Task AssertConflictAsync(HttpResponseMessage response, string expected)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(expected, await ReadProblemDetailAsync(response));
    }

    private static Task<HttpResponseMessage> UploadPhotoAsync(HttpClient technician, Guid appointmentId)
    {
        var part = new ByteArrayContent(TestImages.Jpeg());
        part.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        return technician.PostAsync($"/api/me/appointments/{appointmentId}/photos", new MultipartFormDataContent { { part, "photos", "before.jpg" } });
    }

    /// <summary>
    /// Zoe starts at 09:00, records work and needs another visit at 09:30; the office books Ana for 13:00; Ana starts,
    /// records 40 minutes and completes at 13:45.
    /// </summary>
    private async Task<(Guid WorkOrderId, Guid FirstVisit, Guid SecondVisit)> TwoVisitJobAsync()
    {
        var (zoeId, zoe) = await TechnicianAsync("Zoe");
        var (anaId, ana) = await TechnicianAsync("Ana");
        var (workOrderId, firstVisit) = await BookAsync(zoeId);

        await AdvanceToAsync(NineAm);
        await OkJsonAsync(PostAsync(zoe, $"/api/me/appointments/{firstVisit}/start"));
        await AdvanceToAsync(NineAm.AddMinutes(30));
        await OkJsonAsync(PostAsync(zoe, $"/api/me/appointments/{firstVisit}/labour", new { start = Iso(NineAm), end = Iso(NineAm.AddMinutes(30)), note = "Found the leak" }));
        await OkJsonAsync(PostAsync(zoe, $"/api/me/appointments/{firstVisit}/materials", new { description = "Copper pipe", quantity = 1.5, unit = "m" }));
        await OkJsonAsync(PostAsync(zoe, $"/api/me/appointments/{firstVisit}/notes", new { text = "Valve needs replacing" }));
        await OkJsonAsync(UploadPhotoAsync(zoe, firstVisit));
        await OkJsonAsync(PostAsync(zoe, $"/api/me/appointments/{firstVisit}/needs-another-visit", new { reason = "Valve on order" }));

        var secondVisit = await BookAnotherVisitAsync(workOrderId, anaId, OnePm);
        await AdvanceToAsync(OnePm);
        await OkJsonAsync(PostAsync(ana, $"/api/me/appointments/{secondVisit}/start"));
        await AdvanceToAsync(OnePm.AddMinutes(45));
        await OkJsonAsync(PostAsync(ana, $"/api/me/appointments/{secondVisit}/labour", new { start = Iso(OnePm), end = Iso(OnePm.AddMinutes(40)) }));
        await OkJsonAsync(PostAsync(ana, $"/api/me/appointments/{secondVisit}/complete", new { summary = "Replaced the valve" }));

        return (workOrderId, firstVisit, secondVisit);
    }

    // ---- Work done and visit outcomes ----------------------------------------------------------

    [Fact]
    public async Task WorkDone_ShowsEveryVisitsRecords_WithTheOutcomeOfEachVisit()
    {
        var (workOrderId, firstVisit, secondVisit) = await TwoVisitJobAsync();

        var response = await Client.GetAsync($"/api/work-orders/{workOrderId}");
        var raw = await response.Content.ReadAsStringAsync();
        var workOrder = await OkJsonAsync(response);

        Assert.Equal("Completed", workOrder.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, workOrder.GetProperty("appointment").ValueKind);

        var work = workOrder.GetProperty("workDone");
        Assert.Equal(("Zoe", "Ana", "Replaced the valve", 70),
            (work.GetProperty("startedByName").GetString(), work.GetProperty("completedByName").GetString(),
                work.GetProperty("completionSummary").GetString(), work.GetProperty("totalLabourMinutes").GetInt32()));
        Assert.Equal(NineAm.UtcDateTime, work.GetProperty("startedAtUtc").GetDateTime().ToUniversalTime());
        Assert.Equal(new[] { ("Zoe", firstVisit), ("Ana", secondVisit) },
            work.GetProperty("labour").EnumerateArray().Select(l => (l.GetProperty("recordedByName").GetString()!, l.GetProperty("appointmentId").GetGuid())));
        var material = Assert.Single(work.GetProperty("materials").EnumerateArray());
        Assert.Equal(("Copper pipe", 1.5m, "m"), (material.GetProperty("description").GetString(), material.GetProperty("quantity").GetDecimal(), material.GetProperty("unit").GetString()));
        Assert.Equal("Valve needs replacing", Assert.Single(work.GetProperty("notes").EnumerateArray()).GetProperty("text").GetString());
        var photo = Assert.Single(work.GetProperty("photos").EnumerateArray());
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync($"/api/work-orders/{workOrderId}/photos/{photo.GetProperty("id").GetGuid()}")).StatusCode);
        Assert.DoesNotContain("storagePath", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("isOwn", raw);

        // Visits, newest first, each with its outcome.
        var visits = workOrder.GetProperty("completedAppointments").EnumerateArray().ToList();
        Assert.Equal(new[] { secondVisit, firstVisit }, visits.Select(v => v.GetProperty("id").GetGuid()));
        Assert.Equal(("Ana", "JobCompleted", "Ana"),
            (visits[0].GetProperty("technicianName").GetString(), visits[0].GetProperty("outcome").GetString(), visits[0].GetProperty("completedByName").GetString()));
        Assert.Equal(("NeedsAnotherVisit", "Valve on order"), (visits[1].GetProperty("outcome").GetString(), visits[1].GetProperty("outcomeReason").GetString()));

        Assert.Equal(
            new[] { "Draft", "Scheduled", "InProgress", "OnHold", "Scheduled", "InProgress", "Completed" },
            workOrder.GetProperty("statusHistory").EnumerateArray().Select(c => c.GetProperty("toStatus").GetString()));
    }

    [Fact]
    public async Task ADraftWorkOrder_HasEmptyWorkDone()
    {
        var requestId = await CreateServiceRequestAsync();
        await Client.PostAsJsonAsync($"/api/service-requests/{requestId}/review", new { });
        var converted = await Client.PostAsJsonAsync($"/api/service-requests/{requestId}/convert", new { });
        Assert.Equal(HttpStatusCode.Created, converted.StatusCode);
        var workOrder = await ReadJsonAsync(converted);

        var work = workOrder.GetProperty("workDone");
        Assert.Equal((JsonValueKind.Null, 0), (work.GetProperty("startedAtUtc").ValueKind, work.GetProperty("totalLabourMinutes").GetInt32()));
        Assert.Empty(work.GetProperty("labour").EnumerateArray());
        Assert.Empty(workOrder.GetProperty("completedAppointments").EnumerateArray());
    }

    // ---- scheduling another visit, and cancelling it (R1) -----------------------------------

    [Fact]
    public async Task AnOnHoldJob_CanOnlyBeScheduledForAnotherVisit_AndCancellingThatVisitReturnsItToOnHold()
    {
        var (zoeId, zoe) = await TechnicianAsync("Zoe");
        var (workOrderId, firstVisit) = await BookAsync(zoeId);
        await AdvanceToAsync(NineAm.AddMinutes(5));
        await OkJsonAsync(PostAsync(zoe, $"/api/me/appointments/{firstVisit}/needs-another-visit", new { reason = "No access" }));

        var onHold = await WorkOrderAsync(workOrderId);
        Assert.Equal("OnHold", onHold.GetProperty("status").GetString());
        await AssertConflictAsync(await EditAsync(onHold, "Changed"), WorkOrderStatusMessages.CantEdit(Domain.WorkOrders.WorkOrderStatus.OnHold));
        await AssertConflictAsync(
            await Client.PostAsJsonAsync($"/api/work-orders/{workOrderId}/appointment/cancel", new { reason = "x" }), WorkOrderStatusMessages.OnHoldNoVisit);
        await AssertConflictAsync(
            await Client.PutAsJsonAsync($"/api/work-orders/{workOrderId}/appointment", new { technicianId = zoeId, start = OnePm }), WorkOrderStatusMessages.OnHoldNoVisit);

        await BookAnotherVisitAsync(workOrderId, zoeId, NzTime.At(Monday.AddDays(1), 9));
        var cancelled = await OkJsonAsync(Office.PostAsJsonAsync($"/api/work-orders/{workOrderId}/appointment/cancel", new { reason = "Customer away" }));

        Assert.Equal("OnHold", cancelled.GetProperty("status").GetString());
        var last = cancelled.GetProperty("statusHistory").EnumerateArray().Last();
        Assert.Equal(("Scheduled", "OnHold", "Customer away"),
            (last.GetProperty("fromStatus").GetString(), last.GetProperty("toStatus").GetString(), last.GetProperty("note").GetString()));
        Assert.Single(cancelled.GetProperty("cancelledAppointments").EnumerateArray());
        Assert.Single(cancelled.GetProperty("completedAppointments").EnumerateArray());
    }

    [Fact]
    public async Task ANoAccessVisitMarkedEarly_FreesTheRestOfItsSlot()
    {
        var (zoeId, zoe) = await TechnicianAsync("Zoe");
        var (_, firstVisit) = await BookAsync(zoeId);
        await AdvanceToAsync(NineAm.AddMinutes(5));
        await OkJsonAsync(PostAsync(zoe, $"/api/me/appointments/{firstVisit}/needs-another-visit", new { reason = "No access" }));

        // 09:30–10:30 overlaps the original 09:00–10:00 booking, which no longer counts.
        await BookAsync(zoeId, NineAm.AddMinutes(30));
    }

    // ---- what the office can't do once a job has started ---------------------------------------

    [Fact]
    public async Task AnInProgressJob_CantBeEditedRescheduledOrCancelled_WithAClearReason()
    {
        var (zoeId, zoe) = await TechnicianAsync("Zoe");
        var (workOrderId, visit) = await BookAsync(zoeId);
        await AdvanceToAsync(NineAm);
        await OkJsonAsync(PostAsync(zoe, $"/api/me/appointments/{visit}/start"));
        var workOrder = await WorkOrderAsync(workOrderId);

        await AssertConflictAsync(await EditAsync(workOrder, "Changed"), "This job is in progress, so its details can't be edited.");
        await AssertConflictAsync(
            await Client.PutAsJsonAsync($"/api/work-orders/{workOrderId}/appointment", new { technicianId = zoeId, start = OnePm }), WorkOrderStatusMessages.InProgress);
        await AssertConflictAsync(
            await Client.PostAsJsonAsync($"/api/work-orders/{workOrderId}/appointment/cancel", new { reason = "x" }), WorkOrderStatusMessages.InProgress);
        await AssertConflictAsync(
            await Client.PostAsJsonAsync($"/api/work-orders/{workOrderId}/appointment", new { technicianId = zoeId, start = OnePm }), WorkOrderStatusMessages.InProgress);
    }

    [Fact]
    public async Task ACompletedJob_CantBeChangedByTheOffice()
    {
        var (workOrderId, _, _) = await TwoVisitJobAsync();
        var workOrder = await WorkOrderAsync(workOrderId);
        var anaId = workOrder.GetProperty("completedAppointments")[0].GetProperty("technicianId").GetGuid();
        var tomorrow = NzTime.At(Monday.AddDays(1), 9);

        await AssertConflictAsync(await EditAsync(workOrder, "Changed"), WorkOrderStatusMessages.Completed);
        await AssertConflictAsync(await Client.PostAsJsonAsync($"/api/work-orders/{workOrderId}/appointment", new { technicianId = anaId, start = tomorrow }), WorkOrderStatusMessages.Completed);
        await AssertConflictAsync(await Client.PutAsJsonAsync($"/api/work-orders/{workOrderId}/appointment", new { technicianId = anaId, start = tomorrow }), WorkOrderStatusMessages.Completed);
        await AssertConflictAsync(await Client.PostAsJsonAsync($"/api/work-orders/{workOrderId}/appointment/cancel", new { reason = "x" }), WorkOrderStatusMessages.Completed);
    }

    // ---- the work order list -----------------------------------------------------------------

    [Fact]
    public async Task TheList_ShowsEachJobsTechnicianAndVisit_AndFiltersByTheNewStatuses()
    {
        var (zoeId, zoe) = await TechnicianAsync("Zoe");
        var requestId = await CreateServiceRequestAsync();
        await Client.PostAsJsonAsync($"/api/service-requests/{requestId}/review", new { });
        await Client.PostAsJsonAsync($"/api/service-requests/{requestId}/convert", new { }); // stays Draft, never visited
        var (inProgressId, visit) = await BookAsync(zoeId);
        await AdvanceToAsync(NineAm);
        await OkJsonAsync(PostAsync(zoe, $"/api/me/appointments/{visit}/start"));

        async Task<List<JsonElement>> ListAsync(string status = "") =>
            (await OkJsonAsync(Client.GetAsync($"/api/work-orders{status}"))).EnumerateArray().ToList();

        var all = await ListAsync();
        var started = all.Single(w => w.GetProperty("id").GetGuid() == inProgressId);
        Assert.Equal(("InProgress", "Zoe"), (started.GetProperty("status").GetString(), started.GetProperty("technicianName").GetString()));
        Assert.Equal(NineAm.UtcDateTime, started.GetProperty("appointmentStartUtc").GetDateTime().ToUniversalTime());
        var draft = all.Single(w => w.GetProperty("status").GetString() == "Draft");
        Assert.Equal((JsonValueKind.Null, JsonValueKind.Null), (draft.GetProperty("technicianName").ValueKind, draft.GetProperty("appointmentStartUtc").ValueKind));

        Assert.Equal(new[] { inProgressId }, (await ListAsync("?status=InProgress")).Select(w => w.GetProperty("id").GetGuid()));
        Assert.Empty(await ListAsync("?status=OnHold"));
        Assert.Empty(await ListAsync("?status=Completed"));
    }

    [Fact]
    public async Task TheList_ShowsACompletedJobsLastVisit()
    {
        var (workOrderId, _, _) = await TwoVisitJobAsync();

        var completed = Assert.Single((await OkJsonAsync(Client.GetAsync("/api/work-orders?status=Completed"))).EnumerateArray());

        Assert.Equal((workOrderId, "Ana"), (completed.GetProperty("id").GetGuid(), completed.GetProperty("technicianName").GetString()));
        Assert.Equal(OnePm.UtcDateTime, completed.GetProperty("appointmentStartUtc").GetDateTime().ToUniversalTime());
    }

    // ---- the calendar ------------------------------------------------------------------------

    [Fact]
    public async Task TheCalendar_ShowsCompletedVisits_AndJobsInProgress_ButNotCancelledOnes()
    {
        var (zoeId, zoe) = await TechnicianAsync("Zoe");
        var (anaId, ana) = await TechnicianAsync("Ana");
        var (_, zoesVisit) = await BookAsync(zoeId);
        var (_, anasVisit) = await BookAsync(anaId);
        var (cancelledWorkOrder, _) = await BookAsync(anaId, NzTime.At(Monday, 15));
        await OkJsonAsync(Office.PostAsJsonAsync($"/api/work-orders/{cancelledWorkOrder}/appointment/cancel", new { reason = "Not needed" }));
        await AdvanceToAsync(NineAm.AddMinutes(5));
        await OkJsonAsync(PostAsync(zoe, $"/api/me/appointments/{zoesVisit}/needs-another-visit", new { reason = "No access" }));
        await OkJsonAsync(PostAsync(ana, $"/api/me/appointments/{anasVisit}/start"));

        var week = await OkJsonAsync(Client.GetAsync($"/api/schedule/week?start={Monday:yyyy-MM-dd}"));

        JsonElement Row(string name) => week.GetProperty("technicians").EnumerateArray().Single(t => t.GetProperty("displayName").GetString() == name);
        var zoesEntry = Assert.Single(Row("Zoe").GetProperty("appointments").EnumerateArray());
        Assert.Equal(("Completed", "NeedsAnotherVisit", "OnHold"),
            (zoesEntry.GetProperty("appointmentStatus").GetString(), zoesEntry.GetProperty("outcome").GetString(), zoesEntry.GetProperty("workOrderStatus").GetString()));
        var anasEntry = Assert.Single(Row("Ana").GetProperty("appointments").EnumerateArray()); // the cancelled one isn't shown
        Assert.Equal(("Scheduled", JsonValueKind.Null, "InProgress"),
            (anasEntry.GetProperty("appointmentStatus").GetString(), anasEntry.GetProperty("outcome").ValueKind, anasEntry.GetProperty("workOrderStatus").GetString()));
    }

    // ---- profile edits blocked by a job in progress ------------------------------------------------

    [Fact]
    public async Task AJobInProgressPastItsBookedEnd_StillBlocksConflictingProfileEdits_UntilItIsCompleted()
    {
        var (zoeId, zoe) = await TechnicianAsync("Zoe");
        var (workOrderId, visit) = await BookAsync(zoeId);
        await AdvanceToAsync(NineAm);
        await OkJsonAsync(PostAsync(zoe, $"/api/me/appointments/{visit}/start"));
        // The booking was 09:00–10:00; at 10:30 the job is still in progress.
        await AdvanceToAsync(NzTime.At(Monday, 10, 30));

        var deactivate = await Client.PostAsync($"/api/technicians/{zoeId}/deactivate", null);
        var removeSkill = await Client.PutAsJsonAsync($"/api/technicians/{zoeId}/skills", new { serviceCategoryIds = Array.Empty<Guid>() });

        Assert.Equal(HttpStatusCode.Conflict, deactivate.StatusCode);
        var conflict = Assert.Single((await ReadJsonAsync(deactivate)).GetProperty("conflictingAppointments").EnumerateArray());
        Assert.Equal((workOrderId, "TechnicianDeactivated"), (conflict.GetProperty("workOrderId").GetGuid(), conflict.GetProperty("reason").GetString()));
        Assert.Equal("SkillRemoved", Assert.Single((await ReadJsonAsync(removeSkill)).GetProperty("conflictingAppointments").EnumerateArray()).GetProperty("reason").GetString());

        await OkJsonAsync(PostAsync(zoe, $"/api/me/appointments/{visit}/labour", new { start = Iso(NineAm), end = Iso(NzTime.At(Monday, 10, 30)) }));
        await OkJsonAsync(PostAsync(zoe, $"/api/me/appointments/{visit}/complete", new { summary = "Done" }));
        Assert.Equal(HttpStatusCode.OK, (await Client.PostAsync($"/api/technicians/{zoeId}/deactivate", null)).StatusCode);
    }
}
