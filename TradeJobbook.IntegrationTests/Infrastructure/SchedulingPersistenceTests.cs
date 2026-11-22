using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TradeJobbook.Application.Common;
using TradeJobbook.Domain.Audit;
using TradeJobbook.Domain.Customers;
using TradeJobbook.Domain.Properties;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.Technicians;
using TradeJobbook.Domain.WorkOrders;
using TradeJobbook.IntegrationTests.Support;
using TradeJobbook.Infrastructure.Persistence;
using TradeJobbook.Infrastructure.Persistence.Seed;

namespace TradeJobbook.IntegrationTests.Infrastructure;

/// <summary>
/// Checks the Scenario 2 tables against a real PostgreSQL database: the mappings round-trip, and the database
/// itself enforces the rules the application must never break (no double booking, one work order per request,
/// one scheduled appointment per work order, and protection against overwriting a newer change).
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class SchedulingPersistenceTests : IAsyncLifetime
{
    // 01:00 UTC on Friday 20 November 2026 is 14:00 in Auckland (NZ daylight time, UTC+13).
    private static readonly DateTime Now = new(2026, 11, 20, 1, 0, 0, DateTimeKind.Utc);

    // 20:00 UTC on Sunday 22 November is 09:00 on Monday 23 November in Auckland.
    private static readonly DateTime MondayNineAmNz = new(2026, 11, 22, 20, 0, 0, DateTimeKind.Utc);

    private readonly PostgresFixture _postgres;
    private TestDatabase _database = null!;
    private Guid _adminId;
    private Guid _technicianUserId;
    private Guid _secondTechnicianUserId;

    public SchedulingPersistenceTests(PostgresFixture postgres) => _postgres = postgres;

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync(_postgres);
        _adminId = (await TestUsers.CreateAsync(_database)).Id;
        _technicianUserId = (await TestUsers.CreateAsync(_database, "tech1@example.co.nz", Roles.Technician, "Tama Tech")).Id;
        _secondTechnicianUserId = (await TestUsers.CreateAsync(_database, "tech2@example.co.nz", Roles.Technician, "Mere Tech")).Id;
    }

    public async Task DisposeAsync() => await _database.DisposeAsync();

    private async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        await using var scope = _database.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task WithDbAsync(Func<AppDbContext, Task> action) =>
        WithDbAsync(async db => { await action(db); return true; });

    /// <summary>Saves a customer, property and reviewed request, then converts it. Returns the saved work order.</summary>
    private Task<WorkOrder> SaveDraftWorkOrderAsync(string reference = "WO-000001") => WithDbAsync(async db =>
    {
        var plumbing = await db.TradeTypes.SingleAsync(t => t.Id == TradeTypeSeed.PlumbingId);
        var blockedDrain = await db.ServiceCategories.SingleAsync(c => c.Id == ServiceCategorySeed.BlockedDrain.Id);

        var customer = Customer.Create("Jane", "Smith", null, "021 555 1234", null, null, Now);
        var property = Property.Create(customer.Id, "1 Queen Street", null, "Auckland", null, null, Now);
        var request = ServiceRequest.Create(
            $"SR-{reference}", customer, property, plumbing, blockedDrain, "Blocked sink", "Kitchen sink is blocked",
            ServiceRequestPriority.Normal, ServiceRequestSource.Phone, null, Now);
        request.MarkReviewed(_adminId, "Checked", Now);

        var workOrder = WorkOrder.ConvertFrom(
            request, reference, plumbing, blockedDrain, ServiceRequestPriority.High, "Blocked kitchen sink",
            "Kitchen sink is blocked", 90, _adminId, Now);

        db.AddRange(customer, property, request, workOrder);
        await db.SaveChangesAsync();
        return workOrder;
    });

    private Task<Technician> SaveTechnicianAsync(Guid userId) => WithDbAsync(async db =>
    {
        var technician = Technician.Create(userId, "021 555 0000", Now);
        db.Technicians.Add(technician);
        await db.SaveChangesAsync();
        return technician;
    });

    private Appointment NewAppointment(Guid workOrderId, Guid technicianId, DateTime startUtc, int minutes = 60) =>
        Appointment.Schedule(workOrderId, technicianId, startUtc, minutes, _adminId, Now);

    private Task SaveAsync(params object[] entities) => WithDbAsync(async db =>
    {
        db.AddRange(entities);
        await db.SaveChangesAsync();
    });

    /// <summary>The PostgreSQL error behind a failed save, for checking which rule rejected it.</summary>
    private static async Task<PostgresException> SaveFailsAsync(Func<Task> save)
    {
        var exception = await Assert.ThrowsAsync<DbUpdateException>(save);
        return Assert.IsType<PostgresException>(exception.InnerException);
    }

    [Fact]
    public async Task ReviewedAndConvertedRequest_AndWorkOrderWithHistory_RoundTrip()
    {
        var workOrder = await SaveDraftWorkOrderAsync();

        await WithDbAsync(async db =>
        {
            var savedOrder = await db.WorkOrders.AsNoTracking().Include(w => w.StatusHistory).SingleAsync(w => w.Id == workOrder.Id);
            var savedRequest = await db.ServiceRequests.AsNoTracking().SingleAsync(r => r.Id == workOrder.ServiceRequestId);

            Assert.Equal(WorkOrderStatus.Draft, savedOrder.Status);
            Assert.Equal(ServiceRequestPriority.High, savedOrder.Priority);
            Assert.Equal(90, savedOrder.EstimatedDurationMinutes);
            var entry = Assert.Single(savedOrder.StatusHistory);
            Assert.Equal((null, WorkOrderStatus.Draft, _adminId), (entry.FromStatus, entry.ToStatus, entry.ChangedByUserId));

            Assert.Equal(ServiceRequestStatus.Converted, savedRequest.Status);
            Assert.Equal(ServiceRequestPriority.Normal, savedRequest.Priority); // the original request is unchanged
            Assert.Equal((_adminId, "Checked", Now), (savedRequest.ReviewedByUserId, savedRequest.ReviewNote, savedRequest.ReviewedAtUtc));
            Assert.Equal((_adminId, Now), (savedRequest.ConvertedByUserId, savedRequest.ConvertedAtUtc));
        });
    }

    [Fact]
    public async Task StatusChanges_AreAppendedToTheHistory()
    {
        var workOrder = await SaveDraftWorkOrderAsync();

        await WithDbAsync(async db =>
        {
            var tracked = await db.WorkOrders.Include(w => w.StatusHistory).SingleAsync(w => w.Id == workOrder.Id);
            tracked.MarkScheduled(_adminId, Now.AddMinutes(1));
            tracked.ReturnToUnscheduled(_adminId, "Customer away", Now.AddMinutes(2));
            await db.SaveChangesAsync();
        });

        var history = await WithDbAsync(db => db.WorkOrderStatusHistory.AsNoTracking()
            .Where(c => c.WorkOrderId == workOrder.Id).OrderBy(c => c.ChangedAtUtc).ToListAsync());

        Assert.Equal(
            new (WorkOrderStatus?, WorkOrderStatus, string?)[]
            {
                (null, WorkOrderStatus.Draft, null),
                (WorkOrderStatus.Draft, WorkOrderStatus.Scheduled, null),
                (WorkOrderStatus.Scheduled, WorkOrderStatus.Draft, "Customer away")
            },
            history.Select(c => (c.FromStatus, c.ToStatus, c.Note)));
    }

    [Fact]
    public async Task Technician_ProfileChanges_AreSavedAndRemovedRowsDeleted()
    {
        var technician = await SaveTechnicianAsync(_technicianUserId);
        var timeOffStart = MondayNineAmNz.AddDays(7);

        await WithDbAsync(async db =>
        {
            var tracked = await db.Technicians.Include(t => t.Skills).Include(t => t.WorkingHours).Include(t => t.TimeOff)
                .SingleAsync(t => t.Id == technician.Id);
            var categories = await db.ServiceCategories
                .Where(c => c.Id == ServiceCategorySeed.BlockedDrain.Id || c.Id == ServiceCategorySeed.HotWater.Id).ToListAsync();

            tracked.SetSkills(categories);
            tracked.AddTimeOff(timeOffStart, timeOffStart.AddHours(8), "Dentist", Now);
            await db.SaveChangesAsync();
        });

        await WithDbAsync(async db =>
        {
            var tracked = await db.Technicians.Include(t => t.Skills).Include(t => t.WorkingHours).Include(t => t.TimeOff)
                .SingleAsync(t => t.Id == technician.Id);
            var hotWater = await db.ServiceCategories.SingleAsync(c => c.Id == ServiceCategorySeed.HotWater.Id);

            // Remove a skill, change Monday, drop Tuesday–Friday, add Saturday, and remove the time off.
            tracked.SetSkills(new[] { hotWater });
            tracked.SetWorkingHours(new[]
            {
                new WorkingHoursBlock(DayOfWeek.Monday, new TimeOnly(7, 0), new TimeOnly(15, 0)),
                new WorkingHoursBlock(DayOfWeek.Saturday, new TimeOnly(9, 0), new TimeOnly(12, 0))
            });
            tracked.RemoveTimeOff(tracked.TimeOff.Single().Id);
            await db.SaveChangesAsync();
        });

        await WithDbAsync(async db =>
        {
            var saved = await db.Technicians.AsNoTracking().Include(t => t.Skills).Include(t => t.WorkingHours).Include(t => t.TimeOff)
                .SingleAsync(t => t.Id == technician.Id);

            Assert.Equal(new[] { ServiceCategorySeed.HotWater.Id }, saved.Skills.Select(s => s.ServiceCategoryId));
            Assert.Equal(
                new[]
                {
                    new WorkingHoursBlock(DayOfWeek.Monday, new TimeOnly(7, 0), new TimeOnly(15, 0)),
                    new WorkingHoursBlock(DayOfWeek.Saturday, new TimeOnly(9, 0), new TimeOnly(12, 0))
                },
                saved.WorkingHours.Select(h => h.ToBlock()).OrderBy(b => b.DayOfWeek));
            Assert.Empty(saved.TimeOff);
            Assert.Equal(0, await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM \"TechnicianTimeOff\"").SingleAsync());
        });
    }

    [Fact]
    public async Task Technician_SecondProfileForTheSameAccount_IsRejected()
    {
        await SaveTechnicianAsync(_technicianUserId);

        var error = await SaveFailsAsync(() => SaveTechnicianAsync(_technicianUserId));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal("IX_Technicians_UserId", error.ConstraintName);
    }

    [Fact]
    public async Task Appointment_RoundTripsIncludingCancellation()
    {
        var workOrder = await SaveDraftWorkOrderAsync();
        var technician = await SaveTechnicianAsync(_technicianUserId);
        var appointment = NewAppointment(workOrder.Id, technician.Id, MondayNineAmNz, 90);
        await SaveAsync(appointment);

        await WithDbAsync(async db =>
        {
            var tracked = await db.Appointments.SingleAsync(a => a.Id == appointment.Id);
            tracked.Cancel(_adminId, "Customer away", Now.AddMinutes(5));
            await db.SaveChangesAsync();
        });

        var saved = await WithDbAsync(db => db.Appointments.AsNoTracking().SingleAsync(a => a.Id == appointment.Id));
        Assert.Equal((MondayNineAmNz, MondayNineAmNz.AddMinutes(90)), (saved.StartUtc, saved.EndUtc));
        Assert.Equal(AppointmentStatus.Cancelled, saved.Status);
        Assert.Equal((_adminId, "Customer away"), (saved.CancelledByUserId, saved.CancellationReason));
    }

    [Fact]
    public async Task OverlappingScheduledAppointments_ForOneTechnician_AreRejectedByTheDatabase()
    {
        var first = await SaveDraftWorkOrderAsync("WO-000001");
        var second = await SaveDraftWorkOrderAsync("WO-000002");
        var technician = await SaveTechnicianAsync(_technicianUserId);
        await SaveAsync(NewAppointment(first.Id, technician.Id, MondayNineAmNz, 60));

        // 09:30–10:30 overlaps 09:00–10:00.
        var error = await SaveFailsAsync(() => SaveAsync(NewAppointment(second.Id, technician.Id, MondayNineAmNz.AddMinutes(30), 60)));

        Assert.Equal(PostgresErrorCodes.ExclusionViolation, error.SqlState);
        Assert.Equal("EX_Appointments_NoTechnicianOverlap", error.ConstraintName);
    }

    [Fact]
    public async Task BackToBackAppointments_AndOverlapsWithOtherTechnicians_AreAllowed()
    {
        var first = await SaveDraftWorkOrderAsync("WO-000001");
        var second = await SaveDraftWorkOrderAsync("WO-000002");
        var third = await SaveDraftWorkOrderAsync("WO-000003");
        var technician = await SaveTechnicianAsync(_technicianUserId);
        var otherTechnician = await SaveTechnicianAsync(_secondTechnicianUserId);

        await SaveAsync(NewAppointment(first.Id, technician.Id, MondayNineAmNz, 60));          // 09:00–10:00
        await SaveAsync(NewAppointment(second.Id, technician.Id, MondayNineAmNz.AddHours(1)));  // 10:00–11:00
        await SaveAsync(NewAppointment(third.Id, otherTechnician.Id, MondayNineAmNz, 60));      // same time, other technician

        Assert.Equal(3, await WithDbAsync(db => db.Appointments.CountAsync()));
    }

    [Fact]
    public async Task CancelledAppointments_DoNotBlockTheirTimeSlot()
    {
        var first = await SaveDraftWorkOrderAsync("WO-000001");
        var second = await SaveDraftWorkOrderAsync("WO-000002");
        var technician = await SaveTechnicianAsync(_technicianUserId);
        var cancelled = NewAppointment(first.Id, technician.Id, MondayNineAmNz, 60);
        cancelled.Cancel(_adminId, "Customer away", Now);
        await SaveAsync(cancelled);

        await SaveAsync(NewAppointment(second.Id, technician.Id, MondayNineAmNz, 60));

        Assert.Equal(2, await WithDbAsync(db => db.Appointments.CountAsync()));
    }

    [Fact]
    public async Task SimultaneousOverlappingBookings_OnlyOneSucceeds()
    {
        var workOrders = new List<WorkOrder>();
        for (var i = 1; i <= 5; i++)
        {
            workOrders.Add(await SaveDraftWorkOrderAsync($"WO-00000{i}"));
        }

        var technician = await SaveTechnicianAsync(_technicianUserId);

        // Five people book the same technician for overlapping times at once, each with their own connection.
        var results = await Task.WhenAll(workOrders.Select(async (workOrder, i) =>
        {
            try
            {
                await SaveAsync(NewAppointment(workOrder.Id, technician.Id, MondayNineAmNz.AddMinutes(15 * i), 120));
                return true;
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.ExclusionViolation
            })
            {
                return false;
            }
        }));

        Assert.Equal(1, results.Count(succeeded => succeeded));
        Assert.Equal(1, await WithDbAsync(db => db.Appointments.CountAsync()));
    }

    [Fact]
    public async Task SecondScheduledAppointment_ForOneWorkOrder_IsRejected_ButAllowedAfterCancelling()
    {
        var workOrder = await SaveDraftWorkOrderAsync();
        var technician = await SaveTechnicianAsync(_technicianUserId);
        var otherTechnician = await SaveTechnicianAsync(_secondTechnicianUserId);
        var first = NewAppointment(workOrder.Id, technician.Id, MondayNineAmNz);
        await SaveAsync(first);

        var error = await SaveFailsAsync(() => SaveAsync(NewAppointment(workOrder.Id, otherTechnician.Id, MondayNineAmNz.AddHours(3))));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal("IX_Appointments_WorkOrderId_Scheduled", error.ConstraintName);

        // Rescheduling: cancel the old appointment and book a new one, in one save.
        await WithDbAsync(async db =>
        {
            var tracked = await db.Appointments.SingleAsync(a => a.Id == first.Id);
            tracked.Cancel(_adminId, "Rescheduled", Now);
            db.Appointments.Add(NewAppointment(workOrder.Id, otherTechnician.Id, MondayNineAmNz.AddHours(3)));
            await db.SaveChangesAsync();
        });

        Assert.Equal(1, await WithDbAsync(db => db.Appointments.CountAsync(a => a.Status == AppointmentStatus.Scheduled)));
    }

    [Fact]
    public async Task SecondWorkOrder_ForOneServiceRequest_IsRejected()
    {
        var workOrder = await SaveDraftWorkOrderAsync();

        // The domain never allows this, so insert directly to prove the database also refuses it.
        var exception = await Assert.ThrowsAsync<PostgresException>(() => WithDbAsync(db => db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO "WorkOrders" ("Id", "ReferenceNumber", "ServiceRequestId", "CustomerId", "PropertyId", "TradeTypeId",
                "ServiceCategoryId", "Title", "Description", "Priority", "EstimatedDurationMinutes", "Status", "CreatedAtUtc", "CreatedByUserId")
            SELECT gen_random_uuid(), 'WO-DUPLICATE', "ServiceRequestId", "CustomerId", "PropertyId", "TradeTypeId",
                "ServiceCategoryId", "Title", "Description", "Priority", "EstimatedDurationMinutes", "Status", "CreatedAtUtc", "CreatedByUserId"
            FROM "WorkOrders" WHERE "Id" = {0}
            """,
            workOrder.Id)));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, exception.SqlState);
        Assert.Equal("IX_WorkOrders_ServiceRequestId", exception.ConstraintName);
    }

    [Fact]
    public async Task EstimatedDurationOutsideTheRules_IsRejectedByTheDatabase()
    {
        var workOrder = await SaveDraftWorkOrderAsync();

        var exception = await Assert.ThrowsAsync<PostgresException>(() => WithDbAsync(db => db.Database.ExecuteSqlRawAsync(
            "UPDATE \"WorkOrders\" SET \"EstimatedDurationMinutes\" = 70 WHERE \"Id\" = {0}", workOrder.Id)));

        Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
        Assert.Equal("CK_WorkOrders_EstimatedDuration", exception.ConstraintName);
    }

    [Fact]
    public async Task ConcurrentEdits_ToOneWorkOrder_TheSecondSaveIsRejected()
    {
        var workOrder = await SaveDraftWorkOrderAsync();

        await using var firstScope = _database.CreateScope();
        await using var secondScope = _database.CreateScope();
        var firstDb = firstScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var secondDb = secondScope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Both people open the same work order before either saves.
        var firstCopy = await firstDb.WorkOrders.SingleAsync(w => w.Id == workOrder.Id);
        var secondCopy = await secondDb.WorkOrders.SingleAsync(w => w.Id == workOrder.Id);
        var plumbing = await firstDb.TradeTypes.SingleAsync(t => t.Id == TradeTypeSeed.PlumbingId);
        var blockedDrain = await firstDb.ServiceCategories.SingleAsync(c => c.Id == ServiceCategorySeed.BlockedDrain.Id);

        firstCopy.Edit(plumbing, blockedDrain, ServiceRequestPriority.Urgent, "First edit", "Kitchen sink is blocked", 90);
        await firstDb.SaveChangesAsync();

        secondCopy.Edit(plumbing, blockedDrain, ServiceRequestPriority.Low, "Second edit", "Kitchen sink is blocked", 90);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => secondDb.SaveChangesAsync());

        var saved = await WithDbAsync(db => db.WorkOrders.AsNoTracking().SingleAsync(w => w.Id == workOrder.Id));
        Assert.Equal("First edit", saved.Title);
    }

    [Fact]
    public async Task AuditEvent_RoundTrips_AndDetailsMustBeJson()
    {
        var technician = await SaveTechnicianAsync(_technicianUserId);
        var auditEvent = AuditEvent.Create(
            AuditTargetType.Technician, technician.Id, AuditAction.TechnicianSkillsChanged, _adminId,
            """{"added":["hot-water"],"removed":[]}""", Now);
        await SaveAsync(auditEvent);

        var saved = await WithDbAsync(db => db.AuditEvents.AsNoTracking().SingleAsync(e => e.Id == auditEvent.Id));
        Assert.Equal((AuditTargetType.Technician, technician.Id), (saved.TargetType, saved.TargetId));
        Assert.Equal((AuditAction.TechnicianSkillsChanged, _adminId, Now), (saved.Action, saved.ActorUserId, saved.OccurredAtUtc));
        Assert.Contains("hot-water", saved.Details);

        var notJson = AuditEvent.Create(
            AuditTargetType.Technician, technician.Id, AuditAction.TechnicianDeactivated, _adminId, "not json", Now);
        var error = await SaveFailsAsync(() => SaveAsync(notJson));
        Assert.Equal(PostgresErrorCodes.InvalidTextRepresentation, error.SqlState);
    }

    [Fact]
    public async Task NewAccounts_DoNotNeedAPasswordChange()
    {
        var mustChange = await WithDbAsync(db => db.Users.AsNoTracking().Select(u => u.MustChangePassword).ToListAsync());

        Assert.Equal(3, mustChange.Count);
        Assert.All(mustChange, Assert.False);
    }
}
