using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TradeJobbook.Application.Common;
using TradeJobbook.Domain.Customers;
using TradeJobbook.Domain.Properties;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.Technicians;
using TradeJobbook.Domain.WorkOrders;
using TradeJobbook.Infrastructure.Persistence;
using TradeJobbook.Infrastructure.Persistence.Seed;
using TradeJobbook.IntegrationTests.Support;

namespace TradeJobbook.IntegrationTests.Infrastructure;

/// <summary>
/// Checks the Scenario 4 tables against a real PostgreSQL database: costing round-trips with exact amounts, removed
/// rows are deleted, one rate per technician per date, and the database rejects out-of-range or inconsistent costing.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class JobCostingPersistenceTests : IAsyncLifetime
{
    // 01:00 UTC on Friday 20 November 2026 is 14:00 in Auckland.
    private static readonly DateTime Now = new(2026, 11, 20, 1, 0, 0, DateTimeKind.Utc);

    // 20:00 UTC on Sunday 22 November is 09:00 on Monday 23 November in Auckland.
    private static readonly DateTime MondayNineAmNz = new(2026, 11, 22, 20, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime DuringVisit = MondayNineAmNz.AddMinutes(30);
    private static readonly DateTime Later = MondayNineAmNz.AddDays(1);

    private static readonly DateOnly FirstOfNovember = new(2026, 11, 1);
    private static readonly DateOnly FirstOfDecember = new(2026, 12, 1);

    private readonly PostgresFixture _postgres;
    private TestDatabase _database = null!;
    private Guid _adminId;
    private Guid _technicianUserId;
    private Technician _technician = null!;

    public JobCostingPersistenceTests(PostgresFixture postgres) => _postgres = postgres;

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync(_postgres);
        _adminId = (await TestUsers.CreateAsync(_database)).Id;
        _technicianUserId = (await TestUsers.CreateAsync(_database, "tech1@example.co.nz", Roles.Technician, "Tama Tech")).Id;
        _technician = Technician.Create(_technicianUserId, null, Now);
        await WithDbAsync(async db =>
        {
            db.Technicians.Add(_technician);
            await db.SaveChangesAsync();
        });
    }

    public async Task DisposeAsync() => await _database.DisposeAsync();

    private async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        await using var scope = _database.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task WithDbAsync(Func<AppDbContext, Task> action) =>
        WithDbAsync(async db => { await action(db); return true; });

    /// <summary>
    /// Saves a work order that the technician has started, recorded labour and one material on, and (unless told not
    /// to) completed. Returns its ID and the material line's ID.
    /// </summary>
    private Task<(Guid WorkOrderId, Guid MaterialId)> SaveJobAsync(bool complete = true) => WithDbAsync(async db =>
    {
        var plumbing = await db.TradeTypes.SingleAsync(t => t.Id == TradeTypeSeed.PlumbingId);
        var blockedDrain = await db.ServiceCategories.SingleAsync(c => c.Id == ServiceCategorySeed.BlockedDrain.Id);
        var customer = Customer.Create("Jane", "Smith", null, "021 555 1234", null, null, Now);
        var property = Property.Create(customer.Id, "1 Queen Street", null, "Auckland", null, null, Now);
        var request = ServiceRequest.Create(
            "SR-000001", customer, property, plumbing, blockedDrain, "Blocked sink", "Kitchen sink is blocked",
            ServiceRequestPriority.Normal, ServiceRequestSource.Phone, null, Now);
        request.MarkReviewed(_adminId, null, Now);
        var workOrder = WorkOrder.ConvertFrom(
            request, "WO-000001", plumbing, blockedDrain, ServiceRequestPriority.High, "Blocked sink", "Kitchen sink is blocked",
            60, _adminId, Now);
        var visit = Appointment.Schedule(workOrder.Id, _technician.Id, MondayNineAmNz, 60, _adminId, Now);
        workOrder.MarkScheduled(_adminId, Now);
        workOrder.Start(visit, _technicianUserId, MondayNineAmNz);
        workOrder.AddLabour(visit, _technicianUserId, MondayNineAmNz, DuringVisit, null, DuringVisit);
        var material = workOrder.AddMaterial(visit, _technicianUserId, "Copper pipe", 2.75m, "m", DuringVisit);
        if (complete)
        {
            workOrder.Complete(visit, _technicianUserId, "Replaced the trap", DuringVisit);
        }

        db.AddRange(customer, property, request, workOrder, visit);
        await db.SaveChangesAsync();
        return (workOrder.Id, material.Id);
    });

    private Task ChangeWorkOrderAsync(Guid workOrderId, Action<WorkOrder> change) => WithDbAsync(async db =>
    {
        change(await LoadAsync(db, workOrderId));
        await db.SaveChangesAsync();
    });

    private Task ChangeTechnicianAsync(Action<Technician> change) => WithDbAsync(async db =>
    {
        change(await db.Technicians.Include(t => t.CostRates).SingleAsync(t => t.Id == _technician.Id));
        await db.SaveChangesAsync();
    });

    private static Task<WorkOrder> LoadAsync(AppDbContext db, Guid workOrderId, bool tracking = true)
    {
        var query = db.WorkOrders.AsSplitQuery().Include(w => w.MaterialUsages).Include(w => w.Costs);
        return (tracking ? query : query.AsNoTracking()).SingleAsync(w => w.Id == workOrderId);
    }

    [Fact]
    public async Task Costing_RoundTrips_WithExactAmounts_AndWhoSetItAndWhen()
    {
        var (workOrderId, materialId) = await SaveJobAsync();

        await ChangeWorkOrderAsync(workOrderId, workOrder =>
        {
            workOrder.SetCustomerCharge(450.10m, _adminId, Later);
            workOrder.SetMaterialUnitCost(materialId, 12.34m, _adminId, Later);
            workOrder.AddCost(JobCostType.Travel, "Call-out travel", 30.05m, _adminId, Later);
            workOrder.AddCost(JobCostType.Other, "Skip bin", 999_999.99m, _adminId, Later.AddMinutes(1));
        });

        await WithDbAsync(async db =>
        {
            var saved = await LoadAsync(db, workOrderId, tracking: false);

            Assert.Equal((450.10m, _adminId, Later), (saved.CustomerCharge, saved.CustomerChargeSetByUserId, saved.CustomerChargeSetAtUtc));
            var material = Assert.Single(saved.MaterialUsages);
            Assert.Equal((12.34m, _adminId, Later), (material.UnitCost, material.UnitCostSetByUserId, material.UnitCostSetAtUtc));
            Assert.Equal(
                new[] { (JobCostType.Travel, "Call-out travel", 30.05m), (JobCostType.Other, "Skip bin", 999_999.99m) },
                saved.Costs.OrderBy(c => c.CreatedAtUtc).Select(c => (c.Type, c.Description, c.Amount)));
            Assert.All(saved.Costs, c => Assert.Equal(_adminId, c.CreatedByUserId));
        });
    }

    [Fact]
    public async Task ChangingAndDeletingCosts_IsSaved()
    {
        var (workOrderId, _) = await SaveJobAsync();
        Guid travelId = Guid.Empty, parkingId = Guid.Empty;
        await ChangeWorkOrderAsync(workOrderId, workOrder =>
        {
            travelId = workOrder.AddCost(JobCostType.Travel, "Travel", 30m, _adminId, Later).Id;
            parkingId = workOrder.AddCost(JobCostType.Other, "Parking", 8m, _adminId, Later).Id;
        });

        await ChangeWorkOrderAsync(workOrderId, workOrder =>
        {
            workOrder.ChangeCost(travelId, JobCostType.Travel, "Travel (two trips)", 60m, _technicianUserId, Later.AddHours(1));
            workOrder.DeleteCost(parkingId);
        });

        await WithDbAsync(async db =>
        {
            var cost = Assert.Single(await db.JobCosts.AsNoTracking().Where(c => c.WorkOrderId == workOrderId).ToListAsync());
            Assert.Equal((travelId, "Travel (two trips)", 60m), (cost.Id, cost.Description, cost.Amount));
            Assert.Equal((_technicianUserId, Later.AddHours(1)), (cost.ChangedByUserId, cost.ChangedAtUtc));
        });
    }

    [Fact]
    public async Task CostRates_RoundTrip_AndARemovedRateIsDeleted()
    {
        Guid mistakenId = Guid.Empty;
        await ChangeTechnicianAsync(technician =>
        {
            technician.AddCostRate(45.50m, FirstOfNovember, _adminId, Now);
            mistakenId = technician.AddCostRate(55m, FirstOfDecember, _adminId, Now).Id;
        });

        await ChangeTechnicianAsync(technician => technician.RemoveCostRate(mistakenId));

        await WithDbAsync(async db =>
        {
            var saved = await db.Technicians.AsNoTracking().Include(t => t.CostRates).SingleAsync(t => t.Id == _technician.Id);
            var rate = Assert.Single(saved.CostRates);
            Assert.Equal((45.50m, FirstOfNovember, _adminId, Now), (rate.HourlyRate, rate.EffectiveFrom, rate.CreatedByUserId, rate.CreatedAtUtc));
            Assert.Equal(45.50m, saved.CostRateOn(FirstOfDecember));
        });
    }

    [Fact]
    public async Task TheDatabase_AllowsOnlyOneRatePerTechnicianPerDate()
    {
        // Two people adding a rate for the same date at the same time: each sees no rate for that date yet.
        await ChangeTechnicianAsync(technician => technician.AddCostRate(45m, FirstOfDecember, _adminId, Now));

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => WithDbAsync(async db =>
        {
            var technician = await db.Technicians.SingleAsync(t => t.Id == _technician.Id); // rates not loaded
            technician.AddCostRate(48m, FirstOfDecember, _adminId, Now);
            await db.SaveChangesAsync();
        }));

        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
    }

    public static TheoryData<string, string> InvalidUpdates => new()
    {
        { "a negative customer charge",
            "UPDATE \"WorkOrders\" SET \"CustomerCharge\" = -1, \"CustomerChargeSetByUserId\" = {user}, \"CustomerChargeSetAtUtc\" = now() WHERE \"Id\" = {workOrder}" },
        { "a customer charge over the maximum",
            "UPDATE \"WorkOrders\" SET \"CustomerCharge\" = 1000000, \"CustomerChargeSetByUserId\" = {user}, \"CustomerChargeSetAtUtc\" = now() WHERE \"Id\" = {workOrder}" },
        { "a customer charge without who set it", "UPDATE \"WorkOrders\" SET \"CustomerCharge\" = 450 WHERE \"Id\" = {workOrder}" },
        { "a negative unit cost",
            "UPDATE \"MaterialUsages\" SET \"UnitCost\" = -1, \"UnitCostSetByUserId\" = {user}, \"UnitCostSetAtUtc\" = now()" },
        { "a unit cost without who set it", "UPDATE \"MaterialUsages\" SET \"UnitCost\" = 12" },
        { "a negative cost line",
            "INSERT INTO \"JobCosts\" VALUES (gen_random_uuid(), {workOrder}, 'Travel', 'Travel', -1, {user}, now(), NULL, NULL)" },
        { "a cost line changed without who changed it",
            "INSERT INTO \"JobCosts\" VALUES (gen_random_uuid(), {workOrder}, 'Travel', 'Travel', 30, {user}, now(), NULL, now())" },
        { "an hourly rate over $500",
            "INSERT INTO \"TechnicianCostRates\" VALUES (gen_random_uuid(), {technician}, 500.01, '2026-12-01', {user}, now())" },
    };

    [Theory]
    [MemberData(nameof(InvalidUpdates))]
    public async Task TheDatabase_RejectsOutOfRangeOrInconsistentCosting(string description, string sql)
    {
        var (workOrderId, _) = await SaveJobAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(() => WithDbAsync(db => db.Database.ExecuteSqlRawAsync(Fill(sql, workOrderId))));

        Assert.True(error.SqlState == PostgresErrorCodes.CheckViolation, $"{description}: expected a check violation, got {error.SqlState}.");
    }

    [Fact]
    public async Task TheDatabase_RejectsACustomerCharge_OnAWorkOrderThatIsNotCompleted()
    {
        var (workOrderId, _) = await SaveJobAsync(complete: false);
        const string sql =
            "UPDATE \"WorkOrders\" SET \"CustomerCharge\" = 450, \"CustomerChargeSetByUserId\" = {user}, \"CustomerChargeSetAtUtc\" = now() WHERE \"Id\" = {workOrder}";

        var error = await Assert.ThrowsAsync<PostgresException>(() => WithDbAsync(db => db.Database.ExecuteSqlRawAsync(Fill(sql, workOrderId))));

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
    }

    private string Fill(string sql, Guid workOrderId) => sql
        .Replace("{workOrder}", $"'{workOrderId}'")
        .Replace("{technician}", $"'{_technician.Id}'")
        .Replace("{user}", $"'{_adminId}'");
}
