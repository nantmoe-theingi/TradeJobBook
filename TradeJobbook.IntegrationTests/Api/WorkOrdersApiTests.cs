using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.Domain.Audit;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.WorkOrders;
using TradeJobbook.Infrastructure.Persistence;
using TradeJobbook.Infrastructure.Persistence.Seed;
using TradeJobbook.IntegrationTests.Support;

namespace TradeJobbook.IntegrationTests.Api;

/// <summary>Scenario 2, step 3: converting reviewed requests into work orders, and editing Draft work orders.</summary>
[Collection(PostgresCollection.Name)]
public sealed class WorkOrdersApiTests : ApiTestBase
{
    public WorkOrdersApiTests(PostgresFixture postgres) : base(postgres)
    {
    }

    // ---- helpers --------------------------------------------------------------

    private async Task<Guid> CreateReviewedRequestAsync()
    {
        var id = await CreateServiceRequestAsync();
        Assert.Equal(HttpStatusCode.OK, (await Client.PostAsJsonAsync($"/api/service-requests/{id}/review", new { })).StatusCode);
        return id;
    }

    private Task<HttpResponseMessage> ConvertAsync(Guid requestId, object? corrections = null) =>
        Client.PostAsJsonAsync($"/api/service-requests/{requestId}/convert", corrections ?? new { });

    private async Task<JsonElement> CreateWorkOrderAsync()
    {
        var response = await ConvertAsync(await CreateReviewedRequestAsync());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadJsonAsync(response);
    }

    private async Task<JsonElement> GetWorkOrderAsync(Guid id) =>
        await ReadJsonAsync(await Client.GetAsync($"/api/work-orders/{id}"));

    private async Task<JsonElement> GetRequestAsync(Guid id) =>
        await ReadJsonAsync(await Client.GetAsync($"/api/service-requests/{id}"));

    /// <summary>A complete, valid edit of the work order; pass changes as anonymous-object properties via the arguments.</summary>
    private static object Edit(
        JsonElement workOrder,
        Guid? tradeTypeId = null,
        Guid? serviceCategoryId = null,
        string? priority = null,
        string? title = null,
        string? description = null,
        int? estimatedDurationMinutes = null,
        uint? rowVersion = null) => new
    {
        tradeTypeId = tradeTypeId ?? workOrder.GetProperty("tradeType").GetProperty("id").GetGuid(),
        serviceCategoryId = serviceCategoryId ?? workOrder.GetProperty("serviceCategory").GetProperty("id").GetGuid(),
        priority = priority ?? workOrder.GetProperty("priority").GetString(),
        title = title ?? workOrder.GetProperty("title").GetString(),
        description = description ?? workOrder.GetProperty("description").GetString(),
        estimatedDurationMinutes = estimatedDurationMinutes ?? workOrder.GetProperty("estimatedDurationMinutes").GetInt32(),
        rowVersion = rowVersion ?? workOrder.GetProperty("rowVersion").GetUInt32()
    };

    private Task<HttpResponseMessage> PutAsync(JsonElement workOrder, object body) =>
        Client.PutAsJsonAsync($"/api/work-orders/{workOrder.GetProperty("id").GetGuid()}", body);

    private async Task<int> WorkOrderCountAsync()
    {
        await using var scope = Database.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().WorkOrders.CountAsync();
    }

    private async Task AssertRequestUnchangedAsync(Guid requestId)
    {
        var request = await GetRequestAsync(requestId);
        Assert.Equal(
            ("Blocked sink", "Kitchen sink is blocked", "High", "Plumbing", "Blocked drain"),
            (request.GetProperty("title").GetString(), request.GetProperty("description").GetString(),
                request.GetProperty("priority").GetString(), request.GetProperty("tradeType").GetProperty("name").GetString(),
                request.GetProperty("serviceCategory").GetProperty("name").GetString()));
    }

    // ---- conversion ---------------------------------------------------------------

    [Fact]
    public async Task Convert_WithoutCorrections_CopiesTheRequest_WithA60MinuteEstimate_AndMarksItConverted()
    {
        var requestId = await CreateReviewedRequestAsync();
        var adminId = await UserIdOfAsync(SignedInAdministratorEmail);

        var response = await ConvertAsync(requestId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var workOrder = await ReadJsonAsync(response);
        var workOrderId = workOrder.GetProperty("id").GetGuid();
        Assert.Equal($"/api/work-orders/{workOrderId}", response.Headers.Location?.AbsolutePath);
        Assert.Equal("WO-000001", workOrder.GetProperty("referenceNumber").GetString());
        Assert.Equal("Draft", workOrder.GetProperty("status").GetString());
        Assert.Equal(("Blocked sink", "Kitchen sink is blocked", "High"),
            (workOrder.GetProperty("title").GetString(), workOrder.GetProperty("description").GetString(), workOrder.GetProperty("priority").GetString()));
        Assert.Equal(ServiceCategorySeed.BlockedDrain.Id, workOrder.GetProperty("serviceCategory").GetProperty("id").GetGuid());
        Assert.Equal(60, workOrder.GetProperty("estimatedDurationMinutes").GetInt32());
        Assert.Equal(requestId, workOrder.GetProperty("serviceRequestId").GetGuid());
        Assert.Equal("SR-000001", workOrder.GetProperty("serviceRequestReferenceNumber").GetString());
        Assert.Equal("Jane Smith", workOrder.GetProperty("customer").GetProperty("name").GetString());
        Assert.Equal("22 Queen Street, Auckland", workOrder.GetProperty("property").GetProperty("address").GetString());
        Assert.Equal(adminId, workOrder.GetProperty("createdByUserId").GetGuid());

        var history = Assert.Single(workOrder.GetProperty("statusHistory").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, history.GetProperty("fromStatus").ValueKind);
        Assert.Equal("Draft", history.GetProperty("toStatus").GetString());
        Assert.Equal((adminId, "Test Administrator"), (history.GetProperty("changedByUserId").GetGuid(), history.GetProperty("changedByName").GetString()));

        var request = await GetRequestAsync(requestId);
        Assert.Equal("Converted", request.GetProperty("status").GetString());
        var conversion = request.GetProperty("conversion");
        Assert.Equal((workOrderId, "WO-000001", adminId),
            (conversion.GetProperty("workOrderId").GetGuid(), conversion.GetProperty("workOrderReferenceNumber").GetString(),
                conversion.GetProperty("convertedByUserId").GetGuid()));
    }

    [Fact]
    public async Task Convert_WithoutABody_UsesTheRequestsValues()
    {
        var requestId = await CreateReviewedRequestAsync();

        var response = await Client.PostAsync($"/api/service-requests/{requestId}/convert", null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Convert_WithCorrections_ChangesTheWorkOrderOnly_NeverTheRequest()
    {
        var requestId = await CreateReviewedRequestAsync();

        var response = await ConvertAsync(requestId, new
        {
            tradeTypeId = TradeTypeSeed.ElectricalId,
            serviceCategoryId = ServiceCategorySeed.Switchboard.Id,
            priority = "Urgent",
            title = "Switchboard tripping",
            description = "Main switch trips when the kettle is on",
            estimatedDurationMinutes = 90
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var workOrder = await ReadJsonAsync(response);
        Assert.Equal(("Electrical", "Switchboard", "Urgent", "Switchboard tripping", 90),
            (workOrder.GetProperty("tradeType").GetProperty("name").GetString(), workOrder.GetProperty("serviceCategory").GetProperty("name").GetString(),
                workOrder.GetProperty("priority").GetString(), workOrder.GetProperty("title").GetString(),
                workOrder.GetProperty("estimatedDurationMinutes").GetInt32()));
        await AssertRequestUnchangedAsync(requestId);
    }

    [Fact]
    public async Task Convert_ARequestThatHasNotBeenReviewed_Returns409_AndUsesNoReferenceNumber()
    {
        var newRequest = await CreateServiceRequestAsync();

        var response = await ConvertAsync(newRequest);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Review the service request before converting it to a work order.", await ReadProblemDetailAsync(response));
        Assert.Equal(0, await WorkOrderCountAsync());
        Assert.Equal("WO-000001", (await CreateWorkOrderAsync()).GetProperty("referenceNumber").GetString());
    }

    [Fact]
    public async Task Convert_Twice_Returns409_AndKeepsOneWorkOrder()
    {
        var requestId = await CreateReviewedRequestAsync();
        await ConvertAsync(requestId);

        var response = await ConvertAsync(requestId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("This service request has already been converted to a work order.", await ReadProblemDetailAsync(response));
        Assert.Equal(1, await WorkOrderCountAsync());
    }

    [Fact]
    public async Task Convert_FiveAtTheSameTime_CreatesExactlyOneWorkOrder()
    {
        var requestId = await CreateReviewedRequestAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => ConvertAsync(requestId)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(4, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await WorkOrderCountAsync());
    }

    public static TheoryData<string, object> InvalidCorrections => new()
    {
        { "The selected service category does not belong to the selected trade type.", new { serviceCategoryId = ServiceCategorySeed.Lighting.Id } },
        { "Estimated duration must be between 15 and 600 minutes, in 15-minute steps.", new { estimatedDurationMinutes = 20 } },
        { "Estimated duration must be between 15 and 600 minutes, in 15-minute steps.", new { estimatedDurationMinutes = 615 } },
        { "Title is required.", new { title = "   " } },
    };

    [Theory]
    [MemberData(nameof(InvalidCorrections))]
    public async Task Convert_InvalidCorrections_Return400_AndLeaveTheRequestReviewed(string expectedMessage, object corrections)
    {
        var requestId = await CreateReviewedRequestAsync();

        var response = await ConvertAsync(requestId, corrections);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(expectedMessage, await ReadProblemDetailAsync(response));
        Assert.Equal("Reviewed", (await GetRequestAsync(requestId)).GetProperty("status").GetString());
        Assert.Equal(0, await WorkOrderCountAsync());
    }

    [Fact]
    public async Task Convert_CategoryDeactivatedSinceTheRequest_Returns400_UntilAnActiveOneIsChosen()
    {
        var requestId = await CreateReviewedRequestAsync();
        await using (var scope = Database.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.ServiceCategories.SingleAsync(c => c.Id == ServiceCategorySeed.BlockedDrain.Id)).Deactivate();
            await db.SaveChangesAsync();
        }

        var refused = await ConvertAsync(requestId);
        var corrected = await ConvertAsync(requestId, new { serviceCategoryId = ServiceCategorySeed.OtherPlumbing.Id });

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal("The selected service category is not active.", await ReadProblemDetailAsync(refused));
        Assert.Equal(HttpStatusCode.Created, corrected.StatusCode);
    }

    [Fact]
    public async Task Convert_UnknownCategoryOrRequest_Returns404()
    {
        var requestId = await CreateReviewedRequestAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await ConvertAsync(requestId, new { serviceCategoryId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ConvertAsync(Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public async Task Convert_UnknownPriorityName_Returns400()
    {
        var requestId = await CreateReviewedRequestAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await ConvertAsync(requestId, new { priority = "Whenever" })).StatusCode);
    }

    // ---- listing and viewing ----------------------------------------------------------------

    [Fact]
    public async Task List_ReturnsNewestFirst_AndCanFilterByStatus()
    {
        var first = (await CreateWorkOrderAsync()).GetProperty("id").GetGuid();
        var second = (await CreateWorkOrderAsync()).GetProperty("id").GetGuid();

        var all = (await ReadJsonAsync(await Client.GetAsync("/api/work-orders"))).EnumerateArray().ToList();

        Assert.Equal(new[] { second, first }, all.Select(w => w.GetProperty("id").GetGuid()));
        Assert.Equal("WO-000002", all[0].GetProperty("referenceNumber").GetString());
        Assert.Equal(("Jane Smith", "Blocked drain", 60),
            (all[0].GetProperty("customerName").GetString(), all[0].GetProperty("serviceCategoryName").GetString(),
                all[0].GetProperty("estimatedDurationMinutes").GetInt32()));
        Assert.Equal(2, (await ReadJsonAsync(await Client.GetAsync("/api/work-orders?status=Draft"))).GetArrayLength());
        Assert.Equal(0, (await ReadJsonAsync(await Client.GetAsync("/api/work-orders?status=Scheduled"))).GetArrayLength());
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.GetAsync("/api/work-orders?status=Done")).StatusCode);
    }

    [Fact]
    public async Task Get_UnknownWorkOrder_Returns404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/work-orders/{Guid.NewGuid()}")).StatusCode);
    }

    // ---- editing --------------------------------------------------------------------------

    [Fact]
    public async Task Edit_Draft_ChangesTheWorkOrder_AuditsTheFieldNames_AndLeavesTheRequestUnchanged()
    {
        var workOrder = await CreateWorkOrderAsync();
        var id = workOrder.GetProperty("id").GetGuid();

        var response = await PutAsync(workOrder, Edit(workOrder,
            tradeTypeId: TradeTypeSeed.PlumbingId, serviceCategoryId: ServiceCategorySeed.BurstOrLeakingPipe.Id,
            title: "Burst pipe under sink", estimatedDurationMinutes: 120));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var edited = await ReadJsonAsync(response);
        Assert.Equal(("Burst or leaking pipe", "Burst pipe under sink", 120, "Draft"),
            (edited.GetProperty("serviceCategory").GetProperty("name").GetString(), edited.GetProperty("title").GetString(),
                edited.GetProperty("estimatedDurationMinutes").GetInt32(), edited.GetProperty("status").GetString()));
        Assert.NotEqual(workOrder.GetProperty("rowVersion").GetUInt32(), edited.GetProperty("rowVersion").GetUInt32());

        var auditEvent = Assert.Single(await GetAuditEventsAsync());
        Assert.Equal(
            (AuditTargetType.WorkOrder, id, AuditAction.WorkOrderEdited, await UserIdOfAsync(SignedInAdministratorEmail)),
            (auditEvent.TargetType, auditEvent.TargetId, auditEvent.Action, auditEvent.ActorUserId));
        Assert.Equal(new[] { "ServiceCategory", "Title", "EstimatedDuration" },
            JsonDocument.Parse(auditEvent.Details!).RootElement.GetProperty("fields").EnumerateArray().Select(f => f.GetString()));
        Assert.DoesNotContain("Burst", auditEvent.Details);

        await AssertRequestUnchangedAsync(workOrder.GetProperty("serviceRequestId").GetGuid());
    }

    [Fact]
    public async Task Edit_NothingChanged_SavesNothing_AndWritesNoAuditEvent()
    {
        var workOrder = await CreateWorkOrderAsync();

        var response = await PutAsync(workOrder, Edit(workOrder, title: "  Blocked sink  "));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(workOrder.GetProperty("rowVersion").GetUInt32(), (await ReadJsonAsync(response)).GetProperty("rowVersion").GetUInt32());
        Assert.Empty(await GetAuditEventsAsync());
    }

    [Fact]
    public async Task Edit_WithAStaleRowVersion_Returns409_AndChangesNothing()
    {
        var loaded = await CreateWorkOrderAsync();
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(loaded, Edit(loaded, title: "First editor"))).StatusCode);

        // A second person saves from a form loaded before the first edit.
        var response = await PutAsync(loaded, Edit(loaded, title: "Second editor"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Someone else changed this record at the same time. Reload it and try again.", await ReadProblemDetailAsync(response));
        Assert.Equal("First editor", (await GetWorkOrderAsync(loaded.GetProperty("id").GetGuid())).GetProperty("title").GetString());
        Assert.Single(await GetAuditEventsAsync());
    }

    [Fact]
    public async Task Edit_TwoAtTheSameTimeFromTheSameVersion_ExactlyOneSucceeds()
    {
        var loaded = await CreateWorkOrderAsync();

        var responses = await Task.WhenAll(
            PutAsync(loaded, Edit(loaded, title: "Editor A")),
            PutAsync(loaded, Edit(loaded, title: "Editor B")));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Single(await GetAuditEventsAsync());
    }

    [Fact]
    public async Task Edit_ScheduledWorkOrder_Returns409()
    {
        var workOrder = await CreateWorkOrderAsync();
        var id = workOrder.GetProperty("id").GetGuid();
        // Scheduling arrives in step 4; until then, mark it Scheduled directly through the domain.
        await using (var scope = Database.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var entity = await db.WorkOrders.SingleAsync(w => w.Id == id);
            entity.MarkScheduled(await UserIdOfAsync(SignedInAdministratorEmail), DateTime.UtcNow);
            await db.SaveChangesAsync();
        }
        var scheduled = await GetWorkOrderAsync(id);

        var response = await PutAsync(scheduled, Edit(scheduled, title: "Changed"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("This work order is scheduled. Cancel the appointment first, then edit and reschedule.", await ReadProblemDetailAsync(response));
        Assert.Equal(2, scheduled.GetProperty("statusHistory").GetArrayLength());
        Assert.Empty(await GetAuditEventsAsync());
    }

    [Fact]
    public async Task Edit_InvalidValues_Return400_AndChangeNothing()
    {
        var workOrder = await CreateWorkOrderAsync();

        var wrongTrade = await PutAsync(workOrder, Edit(workOrder, serviceCategoryId: ServiceCategorySeed.Lighting.Id));
        var badDuration = await PutAsync(workOrder, Edit(workOrder, estimatedDurationMinutes: 50));
        var blankTitle = await PutAsync(workOrder, Edit(workOrder, title: " "));

        Assert.All(new[] { wrongTrade, badDuration, blankTitle }, r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        Assert.Equal("Blocked sink", (await GetWorkOrderAsync(workOrder.GetProperty("id").GetGuid())).GetProperty("title").GetString());
        Assert.Empty(await GetAuditEventsAsync());
    }

    [Fact]
    public async Task Edit_MissingRequiredFields_Returns400()
    {
        var workOrder = await CreateWorkOrderAsync();

        var response = await PutAsync(workOrder, new { title = "Only a title" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await ReadJsonAsync(response)).GetProperty("errors").EnumerateObject().Select(e => e.Name).ToList();
        Assert.Contains("RowVersion", errors);
        Assert.Contains("ServiceCategoryId", errors);
    }

    [Fact]
    public async Task Edit_UnknownWorkOrder_Returns404()
    {
        var workOrder = await CreateWorkOrderAsync();

        var response = await Client.PutAsJsonAsync($"/api/work-orders/{Guid.NewGuid()}", Edit(workOrder));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task StatusHistory_IsStoredInTheDatabase_WithTheFirstEntry()
    {
        var id = (await CreateWorkOrderAsync()).GetProperty("id").GetGuid();

        await using var scope = Database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var change = await db.WorkOrderStatusHistory.AsNoTracking().SingleAsync(c => c.WorkOrderId == id);
        Assert.Equal(((WorkOrderStatus?)null, WorkOrderStatus.Draft), (change.FromStatus, change.ToStatus));
        Assert.Equal(ServiceRequestStatus.Converted, (await db.ServiceRequests.AsNoTracking().SingleAsync()).Status);
    }
}
