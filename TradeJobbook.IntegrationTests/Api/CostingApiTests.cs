using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TradeJobbook.Application.Common;
using TradeJobbook.Application.Costing;
using TradeJobbook.Domain.Audit;
using TradeJobbook.IntegrationTests.Support;

namespace TradeJobbook.IntegrationTests.Api;

/// <summary>
/// Scenario 4, step 2: technician cost rates (Business Owners only) and the money figures the office enters on a
/// completed work order (customer charge, material unit costs, travel and other costs), with permissions and audit.
/// </summary>
/// <remarks>
/// <c>Client</c> is the administrator; <c>Owner</c> is a Business Owner. Both use the real clock, which is before the
/// technicians' Monday; costing doesn't depend on the time it's entered.
/// </remarks>
[Collection(PostgresCollection.Name)]
// Re-declares IAsyncLifetime so xUnit calls this class's set-up, which signs the Business Owner in.
public sealed class CostingApiTests : TechnicianJobApiTestBase, IAsyncLifetime
{
    private const string OwnerEmail = "owner@example.co.nz";
    private static readonly DateOnly LastYear = new(2025, 1, 1);
    private static readonly DateOnly FarFuture = new(2099, 1, 1);

    private HttpClient Owner { get; set; } = null!;

    public CostingApiTests(PostgresFixture postgres) : base(postgres)
    {
    }

    async Task IAsyncLifetime.InitializeAsync()
    {
        await base.InitializeAsync();
        var (owner, antiforgery) = CreateBrowserClient();
        await SignInAsNewUserAsync(owner, antiforgery, OwnerEmail, Roles.BusinessOwner);
        Owner = owner;
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        Owner.Dispose();
        await base.DisposeAsync();
    }

    // ---- helpers --------------------------------------------------------------

    /// <summary>
    /// A job Zoe starts at 09:00, records 40 minutes of labour and one material on, and completes at 09:45. Returns the
    /// work order, the material line and Zoe's technician ID.
    /// </summary>
    private async Task<(Guid WorkOrderId, Guid MaterialUsageId, Guid TechnicianId)> CompletedJobAsync()
    {
        var (technicianId, tech) = await TechnicianAsync("Zoe");
        var (workOrderId, appointmentId) = await BookAsync(technicianId);
        var url = $"/api/me/appointments/{appointmentId}";

        await AdvanceToAsync(NineAm);
        await OkJsonAsync(await PostAsync(tech, $"{url}/start"));
        await AdvanceToAsync(NineAm.AddMinutes(45));
        await OkJsonAsync(await PostAsync(tech, $"{url}/labour", new { start = Iso(NineAm), end = Iso(NineAm.AddMinutes(40)) }));
        await OkJsonAsync(await PostAsync(tech, $"{url}/materials", new { description = "40 mm trap", quantity = 2, unit = "each" }));
        await OkJsonAsync(await PostAsync(tech, $"{url}/complete", new { summary = "Cleared the drain" }));

        var costing = await CostingAsync(Client, workOrderId);
        var materialUsageId = Assert.Single(costing.GetProperty("materials").EnumerateArray()).GetProperty("materialUsageId").GetGuid();
        return (workOrderId, materialUsageId, technicianId);
    }

    private static async Task<JsonElement> CostingAsync(HttpClient client, Guid workOrderId) =>
        await OkJsonAsync(await client.GetAsync($"/api/work-orders/{workOrderId}/costing"));

    private static Task<HttpResponseMessage> SetChargeAsync(HttpClient client, Guid workOrderId, object amount) =>
        client.PutAsJsonAsync($"/api/work-orders/{workOrderId}/costing/customer-charge", new { amount });

    private static Task<HttpResponseMessage> AddCostAsync(HttpClient client, Guid workOrderId, object body) =>
        client.PostAsJsonAsync($"/api/work-orders/{workOrderId}/costing/costs", body);

    private static Task<HttpResponseMessage> AddRateAsync(HttpClient client, Guid technicianId, object hourlyRate, DateOnly effectiveFrom) =>
        client.PostAsJsonAsync($"/api/technicians/{technicianId}/cost-rates", new { hourlyRate, effectiveFrom = effectiveFrom.ToString("yyyy-MM-dd") });

    private async Task<List<AuditEvent>> AuditAsync(Guid targetId, params AuditAction[] actions) =>
        (await GetAuditEventsAsync()).Where(e => e.TargetId == targetId && actions.Contains(e.Action)).ToList();

    private static JsonElement Details(AuditEvent auditEvent) => JsonDocument.Parse(auditEvent.Details!).RootElement;

    private static async Task AssertStatusAsync(HttpStatusCode expected, HttpResponseMessage response) =>
        Assert.True(response.StatusCode == expected, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

    private static async Task AssertProblemAsync(HttpStatusCode expected, HttpResponseMessage response, string detail)
    {
        await AssertStatusAsync(expected, response);
        Assert.Equal(detail, await ReadProblemDetailAsync(response));
    }

    // ---- cost rates --------------------------------------------------------------

    [Fact]
    public async Task Owner_AddsRates_ListedNewestFirst_WithTodaysRate_AndEachAdditionAndRemovalIsAudited()
    {
        var (technicianId, _) = await CreateTechnicianAsync("rina@example.co.nz", "Rina Rates");

        var empty = await OkJsonAsync(await Owner.GetAsync($"/api/technicians/{technicianId}/cost-rates"));
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("currentHourlyRate").ValueKind);
        Assert.Empty(empty.GetProperty("rates").EnumerateArray());
        Assert.Equal("Rina Rates", empty.GetProperty("technicianName").GetString());

        await OkJsonAsync(await AddRateAsync(Owner, technicianId, 45.50m, LastYear));
        var rates = await OkJsonAsync(await AddRateAsync(Owner, technicianId, 52m, FarFuture));

        Assert.Equal(45.50m, rates.GetProperty("currentHourlyRate").GetDecimal());
        var listed = rates.GetProperty("rates").EnumerateArray().ToList();
        Assert.Equal(new[] { "2099-01-01", "2025-01-01" }, listed.Select(r => r.GetProperty("effectiveFrom").GetString()));
        Assert.Equal(new[] { 52m, 45.50m }, listed.Select(r => r.GetProperty("hourlyRate").GetDecimal()));
        Assert.All(listed, r => Assert.Equal("Test BusinessOwner", r.GetProperty("createdByName").GetString()));

        var future = listed[0].GetProperty("id").GetGuid();
        var afterRemoval = await OkJsonAsync(await Owner.DeleteAsync($"/api/technicians/{technicianId}/cost-rates/{future}"));
        Assert.Equal(45.50m, Assert.Single(afterRemoval.GetProperty("rates").EnumerateArray()).GetProperty("hourlyRate").GetDecimal());

        var audit = await AuditAsync(technicianId, AuditAction.TechnicianCostRateAdded, AuditAction.TechnicianCostRateRemoved);
        Assert.Equal(
            new[] { AuditAction.TechnicianCostRateAdded, AuditAction.TechnicianCostRateAdded, AuditAction.TechnicianCostRateRemoved },
            audit.Select(e => e.Action).Order());
        Assert.All(audit, e => Assert.Equal(AuditTargetType.Technician, e.TargetType));
        var ownerId = await UserIdOfAsync(OwnerEmail);
        Assert.All(audit, e => Assert.Equal(ownerId, e.ActorUserId));

        var removed = Details(audit.Single(e => e.Action == AuditAction.TechnicianCostRateRemoved));
        Assert.Equal((future, 52m, "2099-01-01"),
            (removed.GetProperty("costRateId").GetGuid(), removed.GetProperty("hourlyRate").GetDecimal(), removed.GetProperty("effectiveFrom").GetString()));
    }

    [Fact]
    public async Task AddRate_SameDateTwice_OutOfRange_OrMissingFields_Returns400_AndIsNotAudited()
    {
        var (technicianId, _) = await CreateTechnicianAsync("rina@example.co.nz", "Rina Rates");
        await OkJsonAsync(await AddRateAsync(Owner, technicianId, 45m, LastYear));

        await AssertProblemAsync(HttpStatusCode.BadRequest, await AddRateAsync(Owner, technicianId, 48m, LastYear),
            "This technician already has a cost rate from 1 Jan 2025. Remove it first to replace it.");
        await AssertProblemAsync(HttpStatusCode.BadRequest, await AddRateAsync(Owner, technicianId, 500.01m, FarFuture),
            "Hourly cost rate must be between $0.00 and $500.00, in dollars and cents.");
        await AssertStatusAsync(HttpStatusCode.BadRequest, await AddRateAsync(Owner, technicianId, 45.555m, FarFuture));
        await AssertStatusAsync(HttpStatusCode.BadRequest,
            await Owner.PostAsJsonAsync($"/api/technicians/{technicianId}/cost-rates", new { hourlyRate = 45 }));
        await AssertStatusAsync(HttpStatusCode.BadRequest,
            await Owner.PostAsJsonAsync($"/api/technicians/{technicianId}/cost-rates", new { effectiveFrom = "2099-01-01" }));

        Assert.Single(await AuditAsync(technicianId, AuditAction.TechnicianCostRateAdded));
    }

    [Fact]
    public async Task CostRates_UnknownTechnicianOrRate_Returns404()
    {
        var (technicianId, _) = await CreateTechnicianAsync("rina@example.co.nz", "Rina Rates");
        var unknown = Guid.NewGuid();

        await AssertStatusAsync(HttpStatusCode.NotFound, await Owner.GetAsync($"/api/technicians/{unknown}/cost-rates"));
        await AssertStatusAsync(HttpStatusCode.NotFound, await AddRateAsync(Owner, unknown, 45m, LastYear));
        await AssertStatusAsync(HttpStatusCode.NotFound, await Owner.DeleteAsync($"/api/technicians/{technicianId}/cost-rates/{unknown}"));
    }

    [Fact]
    public async Task CostRates_AreForBusinessOwnersOnly()
    {
        var (technicianId, tech) = await TechnicianAsync("Zoe");
        var rateId = (await OkJsonAsync(await AddRateAsync(Owner, technicianId, 45m, LastYear)))
            .GetProperty("rates")[0].GetProperty("id").GetGuid();
        var (anonymous, _) = CreateBrowserClient();

        foreach (var (client, expected) in new[] { (Client, HttpStatusCode.Forbidden), (tech, HttpStatusCode.Forbidden), (anonymous, HttpStatusCode.Unauthorized) })
        {
            await AssertStatusAsync(expected, await client.GetAsync($"/api/technicians/{technicianId}/cost-rates"));
            await AssertStatusAsync(expected, await AddRateAsync(client, technicianId, 99m, FarFuture));
            await AssertStatusAsync(expected, await client.DeleteAsync($"/api/technicians/{technicianId}/cost-rates/{rateId}"));
        }

        Assert.Single((await OkJsonAsync(await Owner.GetAsync($"/api/technicians/{technicianId}/cost-rates"))).GetProperty("rates").EnumerateArray());
    }

    // ---- work order costing --------------------------------------------------------------

    [Fact]
    public async Task Costing_BeforeCompletion_CanBeRead_ButNotChanged()
    {
        var (technicianId, _) = await TechnicianAsync("Zoe");
        var (workOrderId, _) = await BookAsync(technicianId);

        var costing = await CostingAsync(Client, workOrderId);
        Assert.Equal("Scheduled", costing.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, costing.GetProperty("customerCharge").ValueKind);
        Assert.Empty(costing.GetProperty("costs").EnumerateArray());

        await AssertProblemAsync(HttpStatusCode.Conflict, await SetChargeAsync(Client, workOrderId, 250), JobCostingService.NotCompletedMessage);
        await AssertProblemAsync(HttpStatusCode.Conflict,
            await AddCostAsync(Client, workOrderId, new { type = "Travel", description = "Van", amount = 35 }), JobCostingService.NotCompletedMessage);
        Assert.Empty(await AuditAsync(workOrderId, AuditAction.CustomerChargeSet, AuditAction.JobCostAdded));
    }

    [Fact]
    public async Task Costing_UnknownWorkOrderMaterialOrCost_Returns404()
    {
        var (workOrderId, _, _) = await CompletedJobAsync();
        var unknown = Guid.NewGuid();

        await AssertStatusAsync(HttpStatusCode.NotFound, await Client.GetAsync($"/api/work-orders/{unknown}/costing"));
        await AssertStatusAsync(HttpStatusCode.NotFound, await SetChargeAsync(Client, unknown, 250));
        await AssertStatusAsync(HttpStatusCode.NotFound,
            await Client.PutAsJsonAsync($"/api/work-orders/{workOrderId}/costing/materials/{unknown}", new { unitCost = 12 }));
        await AssertStatusAsync(HttpStatusCode.NotFound,
            await Client.PutAsJsonAsync($"/api/work-orders/{workOrderId}/costing/costs/{unknown}", new { type = "Other", description = "Skip", amount = 1 }));
        await AssertStatusAsync(HttpStatusCode.NotFound, await Client.DeleteAsync($"/api/work-orders/{workOrderId}/costing/costs/{unknown}"));
    }

    [Fact]
    public async Task CustomerCharge_IsSetAndChanged_WithWhoAndWhen_AndAuditedOnlyWhenItChanges()
    {
        var (workOrderId, _, _) = await CompletedJobAsync();

        var set = await OkJsonAsync(await SetChargeAsync(Client, workOrderId, 250));
        Assert.Equal(250m, set.GetProperty("customerCharge").GetDecimal());
        Assert.Equal("Test Administrator", set.GetProperty("customerChargeSetByName").GetString());

        await OkJsonAsync(await SetChargeAsync(Owner, workOrderId, 250.00m));
        var changed = await OkJsonAsync(await SetChargeAsync(Owner, workOrderId, 300.5m));
        Assert.Equal(300.50m, changed.GetProperty("customerCharge").GetDecimal());
        Assert.Equal("Test BusinessOwner", changed.GetProperty("customerChargeSetByName").GetString());

        var audit = await AuditAsync(workOrderId, AuditAction.CustomerChargeSet);
        Assert.Equal(2, audit.Count);
        static decimal? Amount(JsonElement value) => value.ValueKind == JsonValueKind.Null ? null : value.GetDecimal();
        var changes = audit.Select(e => (Amount(Details(e).GetProperty("before")), Amount(Details(e).GetProperty("after")))).ToList();
        Assert.Contains(((decimal?)null, (decimal?)250m), changes);
        Assert.Contains(((decimal?)250m, (decimal?)300.50m), changes);
    }

    [Theory]
    [InlineData("-0.01")]
    [InlineData("1000000")]
    [InlineData("12.345")]
    public async Task CustomerCharge_OutOfRangeOrPartCents_Returns400(string amount)
    {
        var (workOrderId, _, _) = await CompletedJobAsync();

        await AssertProblemAsync(HttpStatusCode.BadRequest, await SetChargeAsync(Client, workOrderId, decimal.Parse(amount)),
            "Customer charge must be between $0.00 and $999,999.99, in dollars and cents.");
        await AssertStatusAsync(HttpStatusCode.BadRequest,
            await Client.PutAsJsonAsync($"/api/work-orders/{workOrderId}/costing/customer-charge", new { }));
        Assert.Empty(await AuditAsync(workOrderId, AuditAction.CustomerChargeSet));
    }

    [Fact]
    public async Task MaterialUnitCost_IsSetOnTheLine_AndAudited_WithoutTheDescription()
    {
        var (workOrderId, materialUsageId, _) = await CompletedJobAsync();
        var url = $"/api/work-orders/{workOrderId}/costing/materials/{materialUsageId}";

        var costing = await OkJsonAsync(await Client.PutAsJsonAsync(url, new { unitCost = 12.5m }));
        var line = Assert.Single(costing.GetProperty("materials").EnumerateArray());
        Assert.Equal(("40 mm trap", 2m, "each", 12.50m),
            (line.GetProperty("description").GetString(), line.GetProperty("quantity").GetDecimal(), line.GetProperty("unit").GetString(),
             line.GetProperty("unitCost").GetDecimal()));
        Assert.Equal("Test Administrator", line.GetProperty("unitCostSetByName").GetString());

        await AssertProblemAsync(HttpStatusCode.BadRequest, await Client.PutAsJsonAsync(url, new { unitCost = -1 }),
            "Unit cost must be between $0.00 and $999,999.99, in dollars and cents.");
        await OkJsonAsync(await Client.PutAsJsonAsync(url, new { unitCost = 12.50m }));

        var details = Details(Assert.Single(await AuditAsync(workOrderId, AuditAction.MaterialUnitCostSet)));
        Assert.Equal(new[] { "after", "before", "materialUsageId" }, details.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal((materialUsageId, JsonValueKind.Null, 12.50m),
            (details.GetProperty("materialUsageId").GetGuid(), details.GetProperty("before").ValueKind, details.GetProperty("after").GetDecimal()));
    }

    [Fact]
    public async Task CostLines_AreAddedChangedAndDeleted_AndEachIsAudited_WithoutTheDescription()
    {
        var (workOrderId, _, _) = await CompletedJobAsync();

        var added = await OkJsonAsync(await AddCostAsync(Client, workOrderId, new { type = "Travel", description = "Van to Ponsonby", amount = 35 }));
        var cost = Assert.Single(added.GetProperty("costs").EnumerateArray());
        var costId = cost.GetProperty("id").GetGuid();
        Assert.Equal(("Travel", "Van to Ponsonby", 35m, "Test Administrator"),
            (cost.GetProperty("type").GetString(), cost.GetProperty("description").GetString(), cost.GetProperty("amount").GetDecimal(),
             cost.GetProperty("createdByName").GetString()));
        Assert.Equal(JsonValueKind.Null, cost.GetProperty("changedByName").ValueKind);

        var changed = await OkJsonAsync(await Owner.PutAsJsonAsync($"/api/work-orders/{workOrderId}/costing/costs/{costId}",
            new { type = "Other", description = "Parking", amount = 12.5m }));
        cost = Assert.Single(changed.GetProperty("costs").EnumerateArray());
        Assert.Equal(("Other", "Parking", 12.50m, "Test BusinessOwner"),
            (cost.GetProperty("type").GetString(), cost.GetProperty("description").GetString(), cost.GetProperty("amount").GetDecimal(),
             cost.GetProperty("changedByName").GetString()));

        // Unchanged: nothing saved or audited.
        await OkJsonAsync(await Owner.PutAsJsonAsync($"/api/work-orders/{workOrderId}/costing/costs/{costId}",
            new { type = "Other", description = "Parking", amount = 12.50m }));

        var deleted = await OkJsonAsync(await Client.DeleteAsync($"/api/work-orders/{workOrderId}/costing/costs/{costId}"));
        Assert.Empty(deleted.GetProperty("costs").EnumerateArray());

        var audit = await AuditAsync(workOrderId, AuditAction.JobCostAdded, AuditAction.JobCostChanged, AuditAction.JobCostDeleted);
        Assert.Equal(new[] { AuditAction.JobCostAdded, AuditAction.JobCostChanged, AuditAction.JobCostDeleted }, audit.Select(e => e.Action).Order());
        static (Guid, string?, decimal) Line(JsonElement e) =>
            (e.GetProperty("jobCostId").GetGuid(), e.GetProperty("type").GetString(), e.GetProperty("amount").GetDecimal());

        var addedDetails = Details(audit.Single(e => e.Action == AuditAction.JobCostAdded));
        Assert.Equal(new[] { "amount", "jobCostId", "type" }, addedDetails.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal((costId, "Travel", 35m), Line(addedDetails));

        var changedDetails = Details(audit.Single(e => e.Action == AuditAction.JobCostChanged));
        Assert.Equal(new[] { "Type", "Description", "Amount" }, changedDetails.GetProperty("fields").EnumerateArray().Select(f => f.GetString()));
        Assert.Equal(("Travel", 35m), (changedDetails.GetProperty("before").GetProperty("type").GetString(), changedDetails.GetProperty("before").GetProperty("amount").GetDecimal()));
        Assert.Equal(("Other", 12.50m), (changedDetails.GetProperty("after").GetProperty("type").GetString(), changedDetails.GetProperty("after").GetProperty("amount").GetDecimal()));

        Assert.Equal((costId, "Other", 12.50m), Line(Details(audit.Single(e => e.Action == AuditAction.JobCostDeleted))));
        Assert.All(audit, e => Assert.DoesNotContain("Van", e.Details));
        Assert.All(audit, e => Assert.DoesNotContain("Parking", e.Details));
    }

    [Theory]
    [InlineData("""{"type":"Fuel","description":"Van","amount":35}""")]
    [InlineData("""{"type":99,"description":"Van","amount":35}""")]
    [InlineData("""{"description":"Van","amount":35}""")]
    [InlineData("""{"type":"Travel","description":"  ","amount":35}""")]
    [InlineData("""{"type":"Travel","description":"Van"}""")]
    [InlineData("""{"type":"Travel","description":"Van","amount":-5}""")]
    public async Task CostLine_InvalidInput_Returns400_AndIsNotAudited(string json)
    {
        var (workOrderId, _, _) = await CompletedJobAsync();

        var response = await Client.PostAsync($"/api/work-orders/{workOrderId}/costing/costs",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        await AssertStatusAsync(HttpStatusCode.BadRequest, response);
        Assert.Empty(await AuditAsync(workOrderId, AuditAction.JobCostAdded));
    }

    [Fact]
    public async Task CostLine_DescriptionOver200Characters_Returns400()
    {
        var (workOrderId, _, _) = await CompletedJobAsync();

        await AssertStatusAsync(HttpStatusCode.BadRequest,
            await AddCostAsync(Client, workOrderId, new { type = "Other", description = new string('x', 201), amount = 1 }));
        await OkJsonAsync(await AddCostAsync(Client, workOrderId, new { type = "Other", description = new string('x', 200), amount = 1 }));
    }

    [Fact]
    public async Task Costing_IsForTheOfficeOnly_AndNeverIncludesRatesOrProfit()
    {
        var (workOrderId, materialUsageId, technicianId) = await CompletedJobAsync();
        await OkJsonAsync(await AddRateAsync(Owner, technicianId, 45m, LastYear));
        var (_, tech) = await TechnicianAsync("Ana");
        var (anonymous, _) = CreateBrowserClient();

        foreach (var (client, expected) in new[] { (tech, HttpStatusCode.Forbidden), (anonymous, HttpStatusCode.Unauthorized) })
        {
            await AssertStatusAsync(expected, await client.GetAsync($"/api/work-orders/{workOrderId}/costing"));
            await AssertStatusAsync(expected, await SetChargeAsync(client, workOrderId, 250));
            await AssertStatusAsync(expected,
                await client.PutAsJsonAsync($"/api/work-orders/{workOrderId}/costing/materials/{materialUsageId}", new { unitCost = 1 }));
            await AssertStatusAsync(expected, await AddCostAsync(client, workOrderId, new { type = "Travel", description = "Van", amount = 35 }));
        }

        // Administrators (and, in this step, owners) get only the inputs: no rates, labour cost, totals or profit.
        var costing = await CostingAsync(Client, workOrderId);
        Assert.Equal(
            new[] { "workOrderId", "referenceNumber", "status", "customerCharge", "customerChargeSetByName", "customerChargeSetAtUtc", "materials", "costs" },
            costing.EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public async Task ConcurrentCostAdditions_AreAllSaved_AndAudited()
    {
        var (workOrderId, _, _) = await CompletedJobAsync();

        var responses = await Task.WhenAll(Enumerable.Range(1, 5).Select(i =>
            AddCostAsync(i % 2 == 0 ? Client : Owner, workOrderId, new { type = "Other", description = $"Cost {i}", amount = i })));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(5, (await CostingAsync(Client, workOrderId)).GetProperty("costs").GetArrayLength());
        Assert.Equal(5, (await AuditAsync(workOrderId, AuditAction.JobCostAdded)).Count);
    }
}
