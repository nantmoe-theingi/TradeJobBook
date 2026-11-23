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
/// Shared set-up for the Scenario 3 technician tests. Technicians use an API host whose clock starts at 08:00 NZ on a
/// future Monday and is moved forward by the test; the office uses the normal host to set up and schedule jobs
/// (for 09:00–10:00 unless stated).
/// </summary>
// Re-declares IAsyncLifetime so xUnit calls this class's InitializeAsync and DisposeAsync (which call the base ones).
public abstract class TechnicianJobApiTestBase : ApiTestBase, IAsyncLifetime
{
    private const string OwnPassword = "Tech-Own-Password-26";

    protected static readonly DateOnly Monday = NzTime.NextMonday();
    protected static readonly DateTimeOffset NineAm = NzTime.At(Monday, 9);

    protected AdjustableTimeProvider Clock { get; private set; } = null!;
    private WebApplicationFactory<Program> _technicianHost = null!;
    private readonly List<HttpClient> _technicianClients = new();

    protected TechnicianJobApiTestBase(PostgresFixture postgres) : base(postgres)
    {
    }

    public new async Task InitializeAsync()
    {
        await base.InitializeAsync();
        Clock = new AdjustableTimeProvider(NzTime.At(Monday, 8));
        _technicianHost = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(Clock)));
    }

    public new async Task DisposeAsync()
    {
        foreach (var client in _technicianClients) client.Dispose();
        await _technicianHost.DisposeAsync();
        await base.DisposeAsync();
    }

    // ---- helpers --------------------------------------------------------------

    /// <summary>A technician (Blocked drain skill), signed in on the technician host with their own password.</summary>
    protected async Task<(Guid Id, HttpClient Client)> TechnicianAsync(string name)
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
    protected async Task<(Guid WorkOrderId, Guid AppointmentId)> BookAsync(Guid technicianId, DateTimeOffset? start = null)
    {
        var requestId = await CreateServiceRequestAsync();
        await Client.PostAsJsonAsync($"/api/service-requests/{requestId}/review", new { });
        var workOrderId = (await ReadJsonAsync(await Client.PostAsJsonAsync($"/api/service-requests/{requestId}/convert", new { }))).GetProperty("id").GetGuid();
        var scheduled = await Client.PostAsJsonAsync($"/api/work-orders/{workOrderId}/appointment", new { technicianId, start = start ?? NineAm });
        Assert.True(scheduled.StatusCode == HttpStatusCode.OK, await scheduled.Content.ReadAsStringAsync());
        return (workOrderId, (await ReadJsonAsync(scheduled)).GetProperty("appointment").GetProperty("id").GetGuid());
    }

    /// <summary>Moves the technicians' clock forward, keeping their sessions active as real use would.</summary>
    protected async Task AdvanceToAsync(DateTimeOffset target)
    {
        while (Clock.GetUtcNow() < target)
        {
            var step = target - Clock.GetUtcNow();
            Clock.Advance(step < TimeSpan.FromMinutes(20) ? step : TimeSpan.FromMinutes(20));
            foreach (var client in _technicianClients)
            {
                await client.GetAsync("/api/auth/me");
            }
        }
    }

    protected static Task<HttpResponseMessage> PostAsync(HttpClient client, string url, object? body = null) =>
        client.PostAsJsonAsync(url, body ?? new { });

    protected static async Task<JsonElement> OkJsonAsync(HttpResponseMessage response)
    {
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await ReadJsonAsync(response);
    }

    protected static string Iso(DateTimeOffset time) => time.ToString("O");

    protected async Task<List<AuditEvent>> WorkOrderAuditAsync(Guid workOrderId) =>
        (await GetAuditEventsAsync()).Where(e => e.TargetId == workOrderId).ToList();

    /// <summary>Books another visit for an on-hold work order the way the scheduling service will in step 4.</summary>
    protected async Task<Guid> BookAnotherVisitDirectlyAsync(Guid workOrderId, Guid technicianId, DateTimeOffset start)
    {
        await using var scope = Database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var adminId = await UserIdOfAsync(SignedInAdministratorEmail);
        var workOrder = await db.WorkOrders.SingleAsync(w => w.Id == workOrderId);
        var now = Clock.GetUtcNow().UtcDateTime;
        var appointment = Appointment.Schedule(workOrderId, technicianId, start.UtcDateTime, 60, adminId, now);
        workOrder.MarkScheduled(adminId, now);
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();
        return appointment.Id;
    }
}
