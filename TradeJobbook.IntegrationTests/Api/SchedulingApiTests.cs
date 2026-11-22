using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.Application.Common;
using TradeJobbook.Domain.Audit;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Infrastructure.Persistence;
using TradeJobbook.Infrastructure.Persistence.Seed;
using TradeJobbook.IntegrationTests.Support;

namespace TradeJobbook.IntegrationTests.Api;

/// <summary>
/// Scenario 2, step 4: technician availability, scheduling, rescheduling and cancelling appointments, profile-edit
/// conflicts, and the weekly schedule.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class SchedulingApiTests : ApiTestBase
{
    // Next Monday (New Zealand), always in the future; default working hours are 08:00–17:00.
    private static readonly DateOnly Monday = NzTime.NextMonday();
    private static readonly DateTimeOffset MondayTen = NzTime.At(Monday, 10);

    public SchedulingApiTests(PostgresFixture postgres) : base(postgres)
    {
    }

    // ---- helpers --------------------------------------------------------------

    private async Task<Guid> CreateWorkOrderAsync(object? corrections = null)
    {
        var requestId = await CreateServiceRequestAsync();
        Assert.Equal(HttpStatusCode.OK, (await Client.PostAsJsonAsync($"/api/service-requests/{requestId}/review", new { })).StatusCode);
        var converted = await Client.PostAsJsonAsync($"/api/service-requests/{requestId}/convert", corrections ?? new { });
        Assert.Equal(HttpStatusCode.Created, converted.StatusCode);
        return (await ReadJsonAsync(converted)).GetProperty("id").GetGuid();
    }

    /// <summary>A technician with the given skills (Blocked drain by default) and default Mon–Fri 08:00–17:00 hours.</summary>
    private async Task<Guid> CreateTechnicianWithSkillsAsync(string name, params Guid[] categoryIds)
    {
        var (id, _) = await CreateTechnicianAsync($"{name.ToLowerInvariant()}@example.co.nz", name);
        var skills = categoryIds.Length == 0 ? new[] { ServiceCategorySeed.BlockedDrain.Id } : categoryIds;
        Assert.Equal(HttpStatusCode.OK, (await Client.PutAsJsonAsync($"/api/technicians/{id}/skills", new { serviceCategoryIds = skills })).StatusCode);
        return id;
    }

    private Task<HttpResponseMessage> ScheduleAsync(Guid workOrderId, Guid technicianId, DateTimeOffset start, int? durationMinutes = null) =>
        Client.PostAsJsonAsync($"/api/work-orders/{workOrderId}/appointment", new { technicianId, start, durationMinutes });

    private Task<HttpResponseMessage> RescheduleAsync(Guid workOrderId, Guid technicianId, DateTimeOffset start, string? reason = null) =>
        Client.PutAsJsonAsync($"/api/work-orders/{workOrderId}/appointment", new { technicianId, start, reason });

    private Task<HttpResponseMessage> CancelAsync(Guid workOrderId, string? reason) =>
        Client.PostAsJsonAsync($"/api/work-orders/{workOrderId}/appointment/cancel", new { reason });

    private async Task<JsonElement> ScheduledAsync(Guid workOrderId, Guid technicianId, DateTimeOffset start, int? durationMinutes = null)
    {
        var response = await ScheduleAsync(workOrderId, technicianId, start, durationMinutes);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadJsonAsync(response);
    }

    private async Task<JsonElement> GetWorkOrderAsync(Guid id) => await ReadJsonAsync(await Client.GetAsync($"/api/work-orders/{id}"));

    private async Task<JsonElement> OptionsAsync(Guid workOrderId, DateTimeOffset start, int? durationMinutes = null)
    {
        var url = $"/api/work-orders/{workOrderId}/technician-options?start={NzTime.Query(start)}"
            + (durationMinutes is null ? string.Empty : $"&durationMinutes={durationMinutes}");
        var response = await Client.GetAsync(url);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadJsonAsync(response);
    }

    private static List<string> Reasons(JsonElement options, Guid technicianId) =>
        options.GetProperty("technicians").EnumerateArray()
            .Single(t => t.GetProperty("technicianId").GetGuid() == technicianId)
            .GetProperty("unavailableReasons").EnumerateArray().Select(r => r.GetString()!).ToList();

    private async Task<int> ScheduledAppointmentCountAsync()
    {
        await using var scope = Database.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Appointments
            .CountAsync(a => a.Status == AppointmentStatus.Scheduled);
    }

    private static async Task<List<JsonElement>> ConflictsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        return (await ReadJsonAsync(response)).GetProperty("conflictingAppointments").EnumerateArray().ToList();
    }

    // ---- access -----------------------------------------------------------------

    private static readonly string AnyId = Guid.NewGuid().ToString();

    public static TheoryData<string, string> SchedulingEndpoints => new()
    {
        { "GET", $"/api/work-orders/{AnyId}/technician-options?start=2030-01-07T10:00:00Z" },
        { "POST", $"/api/work-orders/{AnyId}/appointment" },
        { "PUT", $"/api/work-orders/{AnyId}/appointment" },
        { "POST", $"/api/work-orders/{AnyId}/appointment/cancel" },
        { "GET", "/api/schedule/week?start=2030-01-07" },
    };

    [Theory]
    [MemberData(nameof(SchedulingEndpoints))]
    public async Task Anonymous_Gets401_AndTechnician_Gets403(string method, string url)
    {
        var (anonymous, _) = CreateBrowserClient();
        var (technician, antiforgery) = CreateBrowserClient();
        await SignInAsNewUserAsync(technician, antiforgery, "role.tech@example.co.nz", Roles.Technician);

        HttpRequestMessage Request() => new(new HttpMethod(method), url) { Content = JsonContent.Create(new { }) };

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.SendAsync(Request())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await technician.SendAsync(Request())).StatusCode);
    }

    // ---- technician options --------------------------------------------------------

    [Fact]
    public async Task Options_ListAvailableTechniciansFirst_WithEveryReasonTheOthersCantComeOtherwise()
    {
        var workOrder = await CreateWorkOrderAsync();
        var available = await CreateTechnicianWithSkillsAsync("Zoe");
        var unqualified = await CreateTechnicianWithSkillsAsync("Hemi", ServiceCategorySeed.HotWater.Id);
        var onLeave = await CreateTechnicianWithSkillsAsync("Ana");
        var booked = await CreateTechnicianWithSkillsAsync("Ben");
        var inactive = await CreateTechnicianWithSkillsAsync("Kiri");
        await Client.PostAsJsonAsync($"/api/technicians/{onLeave}/time-off", new { start = MondayTen.AddHours(-2), end = MondayTen.AddHours(4), reason = "Leave" });
        await ScheduledAsync(await CreateWorkOrderAsync(), booked, MondayTen.AddMinutes(30));
        await Client.PostAsync($"/api/technicians/{inactive}/deactivate", null);

        var options = await OptionsAsync(workOrder, MondayTen);

        var technicians = options.GetProperty("technicians").EnumerateArray().ToList();
        Assert.Equal(available, technicians[0].GetProperty("technicianId").GetGuid());
        Assert.True(technicians[0].GetProperty("isAvailable").GetBoolean());
        Assert.All(technicians.Skip(1), t => Assert.False(t.GetProperty("isAvailable").GetBoolean()));
        Assert.Equal(new[] { "NotQualified" }, Reasons(options, unqualified));
        Assert.Equal(new[] { "OnTimeOff" }, Reasons(options, onLeave));
        Assert.Equal(new[] { "OverlappingAppointment" }, Reasons(options, booked));
        Assert.Equal(new[] { "Inactive" }, Reasons(options, inactive));
        // Leaving out the duration uses the work order's 60-minute estimate.
        Assert.Equal(60, options.GetProperty("durationMinutes").GetInt32());
        Assert.Equal(MondayTen.UtcDateTime, options.GetProperty("startUtc").GetDateTime().ToUniversalTime());
    }

    [Fact]
    public async Task Options_OutsideWorkingHours_IsAReason()
    {
        var workOrder = await CreateWorkOrderAsync();
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");

        Assert.Equal(new[] { "OutsideWorkingHours" }, Reasons(await OptionsAsync(workOrder, NzTime.At(Monday, 16, 30)), technician));
        Assert.Empty(Reasons(await OptionsAsync(workOrder, NzTime.At(Monday, 16, 30), 30), technician));
        Assert.Equal(new[] { "OutsideWorkingHours" }, Reasons(await OptionsAsync(workOrder, NzTime.At(Monday.AddDays(5), 10)), technician));
    }

    [Theory]
    [InlineData("start=2020-01-06T10:00:00Z")]        // in the past
    [InlineData("start={monday-10:10}")]              // not on a 15-minute boundary
    [InlineData("start={monday-10:00}&durationMinutes=20")]
    [InlineData("")]                                  // missing
    public async Task Options_InvalidSlot_Returns400(string query)
    {
        var workOrder = await CreateWorkOrderAsync();
        query = query
            .Replace("{monday-10:10}", NzTime.Query(NzTime.At(Monday, 10, 10)))
            .Replace("{monday-10:00}", NzTime.Query(MondayTen));

        var response = await Client.GetAsync($"/api/work-orders/{workOrder}/technician-options?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- scheduling --------------------------------------------------------------------

    [Fact]
    public async Task Schedule_BooksTheTechnician_AndTheWorkOrderBecomesScheduledWithHistory()
    {
        var workOrderId = await CreateWorkOrderAsync();
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");
        var adminId = await UserIdOfAsync(SignedInAdministratorEmail);

        var workOrder = await ScheduledAsync(workOrderId, technician, MondayTen, 90);

        Assert.Equal("Scheduled", workOrder.GetProperty("status").GetString());
        var appointment = workOrder.GetProperty("appointment");
        Assert.Equal((technician, "Zoe", 90, "Scheduled"),
            (appointment.GetProperty("technicianId").GetGuid(), appointment.GetProperty("technicianName").GetString(),
                appointment.GetProperty("durationMinutes").GetInt32(), appointment.GetProperty("status").GetString()));
        Assert.Equal(MondayTen.UtcDateTime, appointment.GetProperty("startUtc").GetDateTime().ToUniversalTime());
        Assert.Equal(MondayTen.AddMinutes(90).UtcDateTime, appointment.GetProperty("endUtc").GetDateTime().ToUniversalTime());

        var latest = workOrder.GetProperty("statusHistory").EnumerateArray().Last();
        Assert.Equal(("Draft", "Scheduled", adminId),
            (latest.GetProperty("fromStatus").GetString(), latest.GetProperty("toStatus").GetString(), latest.GetProperty("changedByUserId").GetGuid()));
    }

    [Fact]
    public async Task Schedule_UsesTheWorkOrdersEstimate_WhenNoDurationIsGiven()
    {
        var workOrderId = await CreateWorkOrderAsync(new { estimatedDurationMinutes = 120 });
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");

        var workOrder = await ScheduledAsync(workOrderId, technician, MondayTen);

        Assert.Equal(120, workOrder.GetProperty("appointment").GetProperty("durationMinutes").GetInt32());
    }

    [Fact]
    public async Task Schedule_UnavailableTechnician_Returns409_AndChangesNothing()
    {
        var workOrderId = await CreateWorkOrderAsync();
        var unqualified = await CreateTechnicianWithSkillsAsync("Hemi", ServiceCategorySeed.HotWater.Id);
        var qualified = await CreateTechnicianWithSkillsAsync("Zoe");

        var notQualified = await ScheduleAsync(workOrderId, unqualified, MondayTen);
        var outsideHours = await ScheduleAsync(workOrderId, qualified, NzTime.At(Monday, 7));

        Assert.Equal(HttpStatusCode.Conflict, notQualified.StatusCode);
        Assert.Contains("don't have the skill for this service category", await ReadProblemDetailAsync(notQualified));
        Assert.Equal(HttpStatusCode.Conflict, outsideHours.StatusCode);
        Assert.Contains("outside their working hours", await ReadProblemDetailAsync(outsideHours));
        Assert.Equal("Draft", (await GetWorkOrderAsync(workOrderId)).GetProperty("status").GetString());
        Assert.Equal(0, await ScheduledAppointmentCountAsync());
    }

    [Fact]
    public async Task Schedule_OverlappingAnotherAppointment_Returns409_ButBackToBackIsAllowed()
    {
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");
        await ScheduledAsync(await CreateWorkOrderAsync(), technician, MondayTen);

        var overlapping = await ScheduleAsync(await CreateWorkOrderAsync(), technician, MondayTen.AddMinutes(45));
        var backToBack = await ScheduleAsync(await CreateWorkOrderAsync(), technician, MondayTen.AddHours(1));

        Assert.Equal(HttpStatusCode.Conflict, overlapping.StatusCode);
        Assert.Contains("already have an appointment", await ReadProblemDetailAsync(overlapping));
        Assert.Equal(HttpStatusCode.OK, backToBack.StatusCode);
    }

    [Fact]
    public async Task Schedule_AnAlreadyScheduledWorkOrder_Returns409()
    {
        var workOrderId = await CreateWorkOrderAsync();
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");
        await ScheduledAsync(workOrderId, technician, MondayTen);

        var response = await ScheduleAsync(workOrderId, technician, MondayTen.AddHours(3));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("This work order already has a scheduled appointment. Reschedule it instead.", await ReadProblemDetailAsync(response));
    }

    [Fact]
    public async Task Schedule_UnknownTechnicianOrWorkOrder_Returns404()
    {
        var workOrderId = await CreateWorkOrderAsync();
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");

        Assert.Equal(HttpStatusCode.NotFound, (await ScheduleAsync(workOrderId, Guid.NewGuid(), MondayTen)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ScheduleAsync(Guid.NewGuid(), technician, MondayTen)).StatusCode);
    }

    [Fact]
    public async Task Schedule_InvalidSlot_Returns400()
    {
        var workOrderId = await CreateWorkOrderAsync();
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");

        Assert.Equal(HttpStatusCode.BadRequest, (await ScheduleAsync(workOrderId, technician, NzTime.At(Monday, 10, 5))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ScheduleAsync(workOrderId, technician, MondayTen, 25)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ScheduleAsync(workOrderId, technician, DateTimeOffset.UtcNow.AddDays(-1))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.PostAsJsonAsync($"/api/work-orders/{workOrderId}/appointment", new { start = MondayTen })).StatusCode);
    }

    [Fact]
    public async Task Schedule_WhenTheCategoryWasDeactivatedAfterConversion_Returns409()
    {
        var workOrderId = await CreateWorkOrderAsync();
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");
        await using (var scope = Database.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.ServiceCategories.SingleAsync(c => c.Id == ServiceCategorySeed.BlockedDrain.Id)).Deactivate();
            await db.SaveChangesAsync();
        }

        var response = await ScheduleAsync(workOrderId, technician, MondayTen);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Edit the work order to choose an active category.", await ReadProblemDetailAsync(response));
        Assert.Equal(0, await ScheduledAppointmentCountAsync());
    }

    [Fact]
    public async Task Schedule_FiveWorkOrdersForTheSameTechnicianAndTimeAtOnce_ExactlyOneIsBooked()
    {
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");
        var workOrders = new List<Guid>();
        for (var i = 0; i < 5; i++)
        {
            workOrders.Add(await CreateWorkOrderAsync());
        }

        var responses = await Task.WhenAll(workOrders.Select(id => ScheduleAsync(id, technician, MondayTen)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(4, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await ScheduledAppointmentCountAsync());
    }

    [Fact]
    public async Task Schedule_OneWorkOrderWithFiveTechniciansAtOnce_ExactlyOneIsBooked()
    {
        var workOrderId = await CreateWorkOrderAsync();
        var technicians = new List<Guid>();
        foreach (var name in new[] { "Ana", "Ben", "Hemi", "Kiri", "Zoe" })
        {
            technicians.Add(await CreateTechnicianWithSkillsAsync(name));
        }

        var responses = await Task.WhenAll(technicians.Select(t => ScheduleAsync(workOrderId, t, MondayTen)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(4, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await ScheduledAppointmentCountAsync());
    }

    [Fact]
    public async Task DatabaseOverlapGuarantee_IsReportedAsAConflict_NotAServerError()
    {
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");
        await ScheduledAsync(await CreateWorkOrderAsync(), technician, MondayTen);
        var otherWorkOrder = await CreateWorkOrderAsync();
        var adminId = await UserIdOfAsync(SignedInAdministratorEmail);

        // Skips the application's checks to reach the exclusion constraint directly.
        await using var scope = Database.CreateScope();
        scope.ServiceProvider.GetRequiredService<AppDbContext>().Appointments.Add(
            Appointment.Schedule(otherWorkOrder, technician, MondayTen.AddMinutes(30).UtcDateTime, 60, adminId, DateTime.UtcNow));

        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(CancellationToken.None));

        Assert.Equal("The technician already has an appointment at that time.", exception.Message);
    }

    // ---- rescheduling --------------------------------------------------------------------

    [Fact]
    public async Task Reschedule_ToAnOverlappingTime_KeepsTheOldAppointmentAsCancelled_AndStaysScheduled()
    {
        var workOrderId = await CreateWorkOrderAsync();
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");
        await ScheduledAsync(workOrderId, technician, MondayTen);

        // Overlaps the work order's own current appointment, which doesn't count against it.
        var response = await RescheduleAsync(workOrderId, technician, MondayTen.AddMinutes(30));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var workOrder = await ReadJsonAsync(response);
        Assert.Equal("Scheduled", workOrder.GetProperty("status").GetString());
        Assert.Equal(MondayTen.AddMinutes(30).UtcDateTime, workOrder.GetProperty("appointment").GetProperty("startUtc").GetDateTime().ToUniversalTime());
        var cancelled = Assert.Single(workOrder.GetProperty("cancelledAppointments").EnumerateArray());
        Assert.Equal(("Cancelled", "Rescheduled"), (cancelled.GetProperty("status").GetString(), cancelled.GetProperty("cancellationReason").GetString()));
        Assert.Equal(2, workOrder.GetProperty("statusHistory").GetArrayLength()); // the status didn't change
        Assert.Equal(1, await ScheduledAppointmentCountAsync());
    }

    [Fact]
    public async Task Reschedule_ToAnotherTechnician_RecordsTheReason()
    {
        var workOrderId = await CreateWorkOrderAsync();
        var first = await CreateTechnicianWithSkillsAsync("Ana");
        var second = await CreateTechnicianWithSkillsAsync("Zoe");
        await ScheduledAsync(workOrderId, first, MondayTen);

        var workOrder = await ReadJsonAsync(await RescheduleAsync(workOrderId, second, MondayTen, "Ana is unwell"));

        Assert.Equal(second, workOrder.GetProperty("appointment").GetProperty("technicianId").GetGuid());
        Assert.Equal("Ana is unwell", workOrder.GetProperty("cancelledAppointments")[0].GetProperty("cancellationReason").GetString());
    }

    [Fact]
    public async Task Reschedule_ToAnUnavailableTechnician_Returns409_AndKeepsTheCurrentAppointment()
    {
        var workOrderId = await CreateWorkOrderAsync();
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");
        var unqualified = await CreateTechnicianWithSkillsAsync("Hemi", ServiceCategorySeed.HotWater.Id);
        await ScheduledAsync(workOrderId, technician, MondayTen);

        var response = await RescheduleAsync(workOrderId, unqualified, MondayTen);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var workOrder = await GetWorkOrderAsync(workOrderId);
        Assert.Equal(technician, workOrder.GetProperty("appointment").GetProperty("technicianId").GetGuid());
        Assert.Empty(workOrder.GetProperty("cancelledAppointments").EnumerateArray());
    }

    [Fact]
    public async Task Reschedule_ADraftWorkOrder_Returns409()
    {
        var workOrderId = await CreateWorkOrderAsync();
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");

        var response = await RescheduleAsync(workOrderId, technician, MondayTen);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // ---- cancelling --------------------------------------------------------------------

    [Fact]
    public async Task Cancel_ReturnsTheWorkOrderToDraft_WithTheReasonInItsHistory()
    {
        var workOrderId = await CreateWorkOrderAsync();
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");
        await ScheduledAsync(workOrderId, technician, MondayTen);

        var response = await CancelAsync(workOrderId, "  Customer away until next month  ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var workOrder = await ReadJsonAsync(response);
        Assert.Equal("Draft", workOrder.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, workOrder.GetProperty("appointment").ValueKind);
        var cancelled = Assert.Single(workOrder.GetProperty("cancelledAppointments").EnumerateArray());
        Assert.Equal("Customer away until next month", cancelled.GetProperty("cancellationReason").GetString());
        Assert.Equal("Test Administrator", cancelled.GetProperty("cancelledByName").GetString());
        var latest = workOrder.GetProperty("statusHistory").EnumerateArray().Last();
        Assert.Equal(("Scheduled", "Draft", "Customer away until next month"),
            (latest.GetProperty("fromStatus").GetString(), latest.GetProperty("toStatus").GetString(), latest.GetProperty("note").GetString()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("501")]
    public async Task Cancel_WithoutAValidReason_Returns400_AndStaysScheduled(string? reason)
    {
        var workOrderId = await CreateWorkOrderAsync();
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");
        await ScheduledAsync(workOrderId, technician, MondayTen);

        var response = await CancelAsync(workOrderId, reason == "501" ? new string('a', 501) : reason);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Scheduled", (await GetWorkOrderAsync(workOrderId)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Cancel_ADraftWorkOrder_Returns409()
    {
        var response = await CancelAsync(await CreateWorkOrderAsync(), "No longer needed");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task CancelEditReschedule_IsCheckedAgainstTheNewCategory()
    {
        var workOrderId = await CreateWorkOrderAsync();
        var drainsOnly = await CreateTechnicianWithSkillsAsync("Zoe");
        var hotWaterToo = await CreateTechnicianWithSkillsAsync("Ana", ServiceCategorySeed.BlockedDrain.Id, ServiceCategorySeed.HotWater.Id);
        await ScheduledAsync(workOrderId, drainsOnly, MondayTen);

        await CancelAsync(workOrderId, "Wrong category; it's the hot water cylinder");
        var draft = await GetWorkOrderAsync(workOrderId);
        var edited = await Client.PutAsJsonAsync($"/api/work-orders/{workOrderId}", new
        {
            tradeTypeId = TradeTypeSeed.PlumbingId,
            serviceCategoryId = ServiceCategorySeed.HotWater.Id,
            priority = "High",
            title = "Hot water cylinder leaking",
            description = "Water pooling under the cylinder",
            estimatedDurationMinutes = 60,
            rowVersion = draft.GetProperty("rowVersion").GetUInt32()
        });
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);

        Assert.Equal(HttpStatusCode.Conflict, (await ScheduleAsync(workOrderId, drainsOnly, MondayTen)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ScheduleAsync(workOrderId, hotWaterToo, MondayTen)).StatusCode);
    }

    // ---- profile edits that conflict with booked appointments ---------------------------------

    [Fact]
    public async Task RemovingANeededSkill_Returns409WithTheAppointment_AndChangesNothing()
    {
        var technician = await CreateTechnicianWithSkillsAsync("Zoe", ServiceCategorySeed.BlockedDrain.Id, ServiceCategorySeed.HotWater.Id);
        var workOrderId = await CreateWorkOrderAsync();
        await ScheduledAsync(workOrderId, technician, MondayTen);
        var auditCount = (await GetAuditEventsAsync()).Count;

        var response = await Client.PutAsJsonAsync($"/api/technicians/{technician}/skills", new { serviceCategoryIds = new[] { ServiceCategorySeed.HotWater.Id } });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("This change conflicts with 1 scheduled appointment. Reassign or cancel it first.", body.GetProperty("detail").GetString());
        var conflict = Assert.Single(body.GetProperty("conflictingAppointments").EnumerateArray());
        Assert.Equal((workOrderId, "WO-000001", "SkillRemoved"),
            (conflict.GetProperty("workOrderId").GetGuid(), conflict.GetProperty("workOrderReferenceNumber").GetString(), conflict.GetProperty("reason").GetString()));
        Assert.Equal(MondayTen.UtcDateTime, conflict.GetProperty("startUtc").GetDateTime().ToUniversalTime());
        Assert.Equal(auditCount, (await GetAuditEventsAsync()).Count);

        // Removing a skill no appointment needs is still fine.
        var unrelated = await Client.PutAsJsonAsync($"/api/technicians/{technician}/skills", new { serviceCategoryIds = new[] { ServiceCategorySeed.BlockedDrain.Id } });
        Assert.Equal(HttpStatusCode.OK, unrelated.StatusCode);
    }

    [Fact]
    public async Task ChangingWorkingHours_ThatWouldExcludeABookedAppointment_Returns409()
    {
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");
        await ScheduledAsync(await CreateWorkOrderAsync(), technician, MondayTen);

        var noMondays = await Client.PutAsJsonAsync($"/api/technicians/{technician}/working-hours", new
        {
            days = new[] { new { dayOfWeek = "Tuesday", startTime = "08:00", endTime = "17:00" } }
        });
        var stillCoversTen = await Client.PutAsJsonAsync($"/api/technicians/{technician}/working-hours", new
        {
            days = new[] { new { dayOfWeek = "Monday", startTime = "09:30", endTime = "12:00" } }
        });

        Assert.Equal("OutsideNewWorkingHours", Assert.Single(await ConflictsAsync(noMondays)).GetProperty("reason").GetString());
        Assert.Equal(HttpStatusCode.OK, stillCoversTen.StatusCode);
    }

    [Fact]
    public async Task AddingTimeOff_OverABookedAppointment_Returns409_ButAdjacentTimeOffIsFine()
    {
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");
        await ScheduledAsync(await CreateWorkOrderAsync(), technician, MondayTen);

        var overlapping = await Client.PostAsJsonAsync($"/api/technicians/{technician}/time-off",
            new { start = MondayTen.AddMinutes(30), end = MondayTen.AddHours(5), reason = "Appointment" });
        var adjacent = await Client.PostAsJsonAsync($"/api/technicians/{technician}/time-off",
            new { start = MondayTen.AddHours(1), end = MondayTen.AddHours(5), reason = "Appointment" });

        Assert.Equal("OverlapsTimeOff", Assert.Single(await ConflictsAsync(overlapping)).GetProperty("reason").GetString());
        Assert.Equal(HttpStatusCode.Created, adjacent.StatusCode);
    }

    [Fact]
    public async Task Deactivating_WithBookedAppointments_Returns409_UntilTheyAreCancelled()
    {
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");
        var first = await CreateWorkOrderAsync();
        var second = await CreateWorkOrderAsync();
        await ScheduledAsync(first, technician, MondayTen);
        await ScheduledAsync(second, technician, MondayTen.AddDays(1));

        var refused = await Client.PostAsync($"/api/technicians/{technician}/deactivate", null);

        var conflicts = await ConflictsAsync(refused);
        Assert.Equal(new[] { first, second }, conflicts.Select(c => c.GetProperty("workOrderId").GetGuid()));
        Assert.All(conflicts, c => Assert.Equal("TechnicianDeactivated", c.GetProperty("reason").GetString()));
        Assert.True((await ReadJsonAsync(await Client.GetAsync($"/api/technicians/{technician}"))).GetProperty("isActive").GetBoolean());
        Assert.DoesNotContain(await GetAuditEventsAsync(), e => e.Action == AuditAction.TechnicianDeactivated);

        await CancelAsync(first, "Reassigning");
        await CancelAsync(second, "Reassigning");
        Assert.Equal(HttpStatusCode.OK, (await Client.PostAsync($"/api/technicians/{technician}/deactivate", null)).StatusCode);
    }

    [Fact]
    public async Task Deactivating_IsNotBlockedByAppointmentsThatHaveAlreadyEnded()
    {
        var technician = await CreateTechnicianWithSkillsAsync("Zoe");
        var workOrderId = await CreateWorkOrderAsync();
        var adminId = await UserIdOfAsync(SignedInAdministratorEmail);
        // Booked last week (directly, as the API only books future times) and finished since.
        await using (var scope = Database.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var lastMonday = NzTime.At(NzTime.NextMonday().AddDays(-14), 10).UtcDateTime;
            db.Appointments.Add(Appointment.Schedule(workOrderId, technician, lastMonday, 60, adminId, lastMonday.AddDays(-1)));
            await db.SaveChangesAsync();
        }

        Assert.Equal(HttpStatusCode.OK, (await Client.PostAsync($"/api/technicians/{technician}/deactivate", null)).StatusCode);
    }

    // ---- weekly schedule -----------------------------------------------------------------------

    [Fact]
    public async Task Week_ShowsTechniciansWithTheirHoursTimeOffAndAppointments()
    {
        var zoe = await CreateTechnicianWithSkillsAsync("Zoe");
        var ana = await CreateTechnicianWithSkillsAsync("Ana");
        var inactive = await CreateTechnicianWithSkillsAsync("Kiri");
        await Client.PostAsync($"/api/technicians/{inactive}/deactivate", null);
        var workOrderId = await CreateWorkOrderAsync();
        await ScheduledAsync(workOrderId, zoe, MondayTen);
        await ScheduledAsync(await CreateWorkOrderAsync(), zoe, NzTime.At(Monday.AddDays(7), 10)); // the following week
        await Client.PostAsJsonAsync($"/api/technicians/{ana}/time-off",
            new { start = NzTime.At(Monday.AddDays(2), 0), end = NzTime.At(Monday.AddDays(3), 0), reason = "Family event" });

        var response = await Client.GetAsync($"/api/schedule/week?start={Monday:yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        var week = await ReadJsonAsync(response);
        Assert.Equal(Monday.ToString("yyyy-MM-dd"), week.GetProperty("weekStart").GetString());
        Assert.Equal(7, week.GetProperty("days").GetArrayLength());
        Assert.Equal(NzTime.At(Monday, 0).UtcDateTime, week.GetProperty("startUtc").GetDateTime().ToUniversalTime());

        var rows = week.GetProperty("technicians").EnumerateArray().ToList();
        Assert.Equal(new[] { "Ana", "Zoe" }, rows.Select(r => r.GetProperty("displayName").GetString())); // Kiri is inactive
        var zoeRow = rows[1];
        Assert.Equal(5, zoeRow.GetProperty("workingHours").GetArrayLength());
        var appointment = Assert.Single(zoeRow.GetProperty("appointments").EnumerateArray());
        Assert.Equal((workOrderId, "Blocked sink", "Jane Smith", "Blocked drain"),
            (appointment.GetProperty("workOrderId").GetGuid(), appointment.GetProperty("title").GetString(),
                appointment.GetProperty("customerName").GetString(), appointment.GetProperty("serviceCategoryName").GetString()));
        Assert.Single(rows[0].GetProperty("timeOff").EnumerateArray());
        Assert.DoesNotContain("Family event", raw);
    }

    [Fact]
    public async Task Week_TradeFilter_ShowsOnlyTechniciansWithASkillInThatTrade()
    {
        await CreateTechnicianWithSkillsAsync("Zoe");
        await CreateTechnicianWithSkillsAsync("Wiremu", ServiceCategorySeed.Switchboard.Id);

        var electrical = await ReadJsonAsync(await Client.GetAsync($"/api/schedule/week?start={Monday:yyyy-MM-dd}&tradeTypeId={TradeTypeSeed.ElectricalId}"));

        Assert.Equal(new[] { "Wiremu" }, electrical.GetProperty("technicians").EnumerateArray().Select(r => r.GetProperty("displayName").GetString()));
        Assert.Equal(HttpStatusCode.NotFound,
            (await Client.GetAsync($"/api/schedule/week?start={Monday:yyyy-MM-dd}&tradeTypeId={Guid.NewGuid()}")).StatusCode);
    }

    [Theory]
    [InlineData("start={tuesday}", "A schedule week must start on a Monday.")]
    [InlineData("", null)]
    [InlineData("start=not-a-date", null)]
    public async Task Week_InvalidStart_Returns400(string query, string? expectedDetail)
    {
        var response = await Client.GetAsync($"/api/schedule/week?{query.Replace("{tuesday}", Monday.AddDays(1).ToString("yyyy-MM-dd"))}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        if (expectedDetail is not null)
        {
            Assert.Equal(expectedDetail, await ReadProblemDetailAsync(response));
        }
    }
}
