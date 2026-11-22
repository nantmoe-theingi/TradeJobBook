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
/// Checks the Scenario 3 tables against a real PostgreSQL database: work records and visit outcomes round-trip, removed
/// records are deleted, a completed visit frees its slot, and the database rejects inconsistent completion data.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class JobCompletionPersistenceTests : IAsyncLifetime
{
    // 01:00 UTC on Friday 20 November 2026 is 14:00 in Auckland.
    private static readonly DateTime Now = new(2026, 11, 20, 1, 0, 0, DateTimeKind.Utc);

    // 20:00 UTC on Sunday 22 November is 09:00 on Monday 23 November in Auckland.
    private static readonly DateTime MondayNineAmNz = new(2026, 11, 22, 20, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime DuringVisit = MondayNineAmNz.AddMinutes(30);

    private readonly PostgresFixture _postgres;
    private TestDatabase _database = null!;
    private Guid _adminId;
    private Guid _technicianUserId;
    private Guid _secondTechnicianUserId;
    private Technician _technician = null!;
    private Technician _secondTechnician = null!;

    public JobCompletionPersistenceTests(PostgresFixture postgres) => _postgres = postgres;

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync(_postgres);
        _adminId = (await TestUsers.CreateAsync(_database)).Id;
        _technicianUserId = (await TestUsers.CreateAsync(_database, "tech1@example.co.nz", Roles.Technician, "Tama Tech")).Id;
        _secondTechnicianUserId = (await TestUsers.CreateAsync(_database, "tech2@example.co.nz", Roles.Technician, "Mere Tech")).Id;
        _technician = Technician.Create(_technicianUserId, null, Now);
        _secondTechnician = Technician.Create(_secondTechnicianUserId, null, Now);
        await WithDbAsync(async db =>
        {
            db.Technicians.AddRange(_technician, _secondTechnician);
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
    /// Saves a work order scheduled with the given technician (Monday 09:00 NZ unless stated), as the scheduling service
    /// would. Returns the IDs of the work order and its appointment.
    /// </summary>
    private Task<(Guid WorkOrderId, Guid AppointmentId)> SaveScheduledWorkOrderAsync(Technician technician, DateTime? startUtc = null, string reference = "WO-000001") =>
        WithDbAsync(async db =>
        {
            var plumbing = await db.TradeTypes.SingleAsync(t => t.Id == TradeTypeSeed.PlumbingId);
            var blockedDrain = await db.ServiceCategories.SingleAsync(c => c.Id == ServiceCategorySeed.BlockedDrain.Id);
            var customer = Customer.Create("Jane", "Smith", null, "021 555 1234", null, null, Now);
            var property = Property.Create(customer.Id, "1 Queen Street", null, "Auckland", null, null, Now);
            var request = ServiceRequest.Create(
                $"SR-{reference}", customer, property, plumbing, blockedDrain, "Blocked sink", "Kitchen sink is blocked",
                ServiceRequestPriority.Normal, ServiceRequestSource.Phone, null, Now);
            request.MarkReviewed(_adminId, null, Now);
            var workOrder = WorkOrder.ConvertFrom(
                request, reference, plumbing, blockedDrain, ServiceRequestPriority.High, "Blocked sink", "Kitchen sink is blocked",
                60, _adminId, Now);
            var appointment = Appointment.Schedule(workOrder.Id, technician.Id, startUtc ?? MondayNineAmNz, 60, _adminId, Now);
            workOrder.MarkScheduled(_adminId, Now);

            db.AddRange(customer, property, request, workOrder, appointment);
            await db.SaveChangesAsync();
            return (workOrder.Id, appointment.Id);
        });

    /// <summary>Loads the work order (with its records) and the appointment, runs the change, and saves.</summary>
    private Task ChangeAsync(Guid workOrderId, Guid appointmentId, Action<WorkOrder, Appointment> change) => WithDbAsync(async db =>
    {
        var workOrder = await LoadAsync(db, workOrderId);
        var appointment = await db.Appointments.SingleAsync(a => a.Id == appointmentId);
        change(workOrder, appointment);
        await db.SaveChangesAsync();
    });

    private static Task<WorkOrder> LoadAsync(AppDbContext db, Guid workOrderId, bool tracking = true)
    {
        var query = db.WorkOrders
            .AsSplitQuery()
            .Include(w => w.StatusHistory)
            .Include(w => w.LabourEntries)
            .Include(w => w.MaterialUsages)
            .Include(w => w.Notes)
            .Include(w => w.Attachments);
        return (tracking ? query : query.AsNoTracking()).SingleAsync(w => w.Id == workOrderId);
    }

    [Fact]
    public async Task ACompletedJob_RoundTrips_WithItsRecordsAndTheVisitOutcome()
    {
        var (workOrderId, appointmentId) = await SaveScheduledWorkOrderAsync(_technician);

        await ChangeAsync(workOrderId, appointmentId, (workOrder, visit) =>
        {
            workOrder.Start(visit, _technicianUserId, MondayNineAmNz);
            workOrder.AddLabour(visit, _technicianUserId, MondayNineAmNz, DuringVisit, "Cleared the drain", DuringVisit);
            workOrder.AddMaterial(visit, _technicianUserId, "Copper pipe", 2.75m, "m", DuringVisit);
            workOrder.AddNote(visit, _technicianUserId, "Roots in the drain", DuringVisit);
            workOrder.AddAttachment(visit, _technicianUserId, "after.jpg", "2026/11/after.jpg", "image/jpeg", 2048, "After", DuringVisit);
            workOrder.Complete(visit, _technicianUserId, "Replaced the trap", DuringVisit);
        });

        await WithDbAsync(async db =>
        {
            var saved = await LoadAsync(db, workOrderId, tracking: false);
            var visit = await db.Appointments.AsNoTracking().SingleAsync(a => a.Id == appointmentId);

            Assert.Equal(WorkOrderStatus.Completed, saved.Status);
            Assert.Equal(("Replaced the trap", DuringVisit, _technicianUserId), (saved.CompletionSummary, saved.CompletedAtUtc, saved.CompletedByUserId));
            Assert.Equal((MondayNineAmNz, _technicianUserId), (saved.StartedAtUtc, saved.StartedByUserId));
            Assert.Equal(
                new[] { WorkOrderStatus.Draft, WorkOrderStatus.Scheduled, WorkOrderStatus.InProgress, WorkOrderStatus.Completed },
                saved.StatusHistory.OrderBy(c => c.ChangedAtUtc).ThenBy(c => (int)c.ToStatus).Select(c => c.ToStatus));

            var labour = Assert.Single(saved.LabourEntries);
            Assert.Equal((appointmentId, _technician.Id, MondayNineAmNz, DuringVisit, "Cleared the drain"),
                (labour.AppointmentId, labour.TechnicianId, labour.StartUtc, labour.EndUtc, labour.Note));
            var material = Assert.Single(saved.MaterialUsages);
            Assert.Equal(("Copper pipe", 2.75m, "m"), (material.Description, material.Quantity, material.Unit));
            Assert.Equal("Roots in the drain", Assert.Single(saved.Notes).Text);
            var photo = Assert.Single(saved.Attachments);
            Assert.Equal(("after.jpg", "image/jpeg", 2048L, "After"), (photo.OriginalFileName, photo.ContentType, photo.FileSizeBytes, photo.Caption));

            Assert.Equal((AppointmentStatus.Completed, AppointmentOutcome.JobCompleted, (string?)null, DuringVisit),
                (visit.Status, visit.Outcome, visit.OutcomeReason, visit.CompletedAtUtc));
        });
    }

    [Fact]
    public async Task RemovingOwnRecords_DeletesTheirRows()
    {
        var (workOrderId, appointmentId) = await SaveScheduledWorkOrderAsync(_technician);
        Guid labourId = default, materialId = default, photoId = default;
        await ChangeAsync(workOrderId, appointmentId, (workOrder, visit) =>
        {
            workOrder.Start(visit, _technicianUserId, MondayNineAmNz);
            labourId = workOrder.AddLabour(visit, _technicianUserId, MondayNineAmNz, DuringVisit, null, DuringVisit).Id;
            materialId = workOrder.AddMaterial(visit, _technicianUserId, "Trap", 1, "each", DuringVisit).Id;
            photoId = workOrder.AddAttachment(visit, _technicianUserId, "a.jpg", "a.jpg", "image/jpeg", 10, null, DuringVisit).Id;
            workOrder.AddNote(visit, _technicianUserId, "Stays", DuringVisit);
        });

        await ChangeAsync(workOrderId, appointmentId, (workOrder, _) =>
        {
            workOrder.DeleteLabour(labourId, _technicianUserId);
            workOrder.DeleteMaterial(materialId, _technicianUserId);
            workOrder.DeleteAttachment(photoId, _technicianUserId);
        });

        await WithDbAsync(async db =>
        {
            Assert.Equal(0, await db.LabourEntries.CountAsync());
            Assert.Equal(0, await db.MaterialUsages.CountAsync());
            Assert.Equal(0, await db.JobAttachments.CountAsync());
            Assert.Equal(1, await db.JobNotes.CountAsync());
        });
    }

    [Fact]
    public async Task FinishingEarly_FreesTheRestOfTheSlot_ForAnotherBooking()
    {
        var (firstWorkOrder, firstVisit) = await SaveScheduledWorkOrderAsync(_technician);
        await ChangeAsync(firstWorkOrder, firstVisit, (workOrder, visit) =>
            workOrder.MarkNeedsAnotherVisit(visit, _technicianUserId, "No access", MondayNineAmNz.AddMinutes(5)));

        // 09:30–10:30 overlaps the original 09:00–10:00 booking, which no longer counts because the visit is completed.
        var (_, secondVisit) = await SaveScheduledWorkOrderAsync(_technician, MondayNineAmNz.AddMinutes(30), "WO-000002");

        await WithDbAsync(async db =>
            Assert.Equal(AppointmentStatus.Scheduled, (await db.Appointments.AsNoTracking().SingleAsync(a => a.Id == secondVisit)).Status));
    }

    [Fact]
    public async Task ANoAccessVisit_ThenALaterVisitWithAnotherTechnician_RoundTrips_AndCancellingItReturnsToOnHold()
    {
        var (workOrderId, firstVisit) = await SaveScheduledWorkOrderAsync(_technician);
        await ChangeAsync(workOrderId, firstVisit, (workOrder, visit) =>
            workOrder.MarkNeedsAnotherVisit(visit, _technicianUserId, "No access: gate locked", MondayNineAmNz));

        // The office books the next visit an hour after the no-access visit, for the following day.
        var bookedAt = MondayNineAmNz.AddHours(1);
        var secondVisit = Appointment.Schedule(workOrderId, _secondTechnician.Id, MondayNineAmNz.AddDays(1), 60, _adminId, bookedAt);
        await WithDbAsync(async db =>
        {
            var workOrder = await LoadAsync(db, workOrderId);
            workOrder.MarkScheduled(_adminId, bookedAt);
            db.Appointments.Add(secondVisit);
            await db.SaveChangesAsync();
        });

        await ChangeAsync(workOrderId, secondVisit.Id, (workOrder, visit) =>
        {
            visit.Cancel(_adminId, "Technician unwell", bookedAt.AddHours(1));
            workOrder.ReturnToUnscheduled(_adminId, "Technician unwell", bookedAt.AddHours(1));
        });

        await WithDbAsync(async db =>
        {
            var saved = await LoadAsync(db, workOrderId, tracking: false);
            var first = await db.Appointments.AsNoTracking().SingleAsync(a => a.Id == firstVisit);

            Assert.Equal(WorkOrderStatus.OnHold, saved.Status);
            Assert.Equal(1, saved.CompletedVisitCount);
            Assert.Null(saved.StartedAtUtc);
            Assert.Equal((AppointmentOutcome.NeedsAnotherVisit, "No access: gate locked"), (first.Outcome, first.OutcomeReason));
            Assert.Equal(
                new[] { WorkOrderStatus.Draft, WorkOrderStatus.Scheduled, WorkOrderStatus.OnHold, WorkOrderStatus.Scheduled, WorkOrderStatus.OnHold },
                saved.StatusHistory.OrderBy(c => c.ChangedAtUtc).ThenBy(c => (int)c.ToStatus).Select(c => c.ToStatus));
        });
    }

    public static TheoryData<string, string> InconsistentUpdates => new()
    {
        { "a completed appointment without an outcome", "UPDATE \"Appointments\" SET \"Status\" = 'Completed' WHERE \"Id\" = {appointment}" },
        { "needs another visit without a reason",
            "UPDATE \"Appointments\" SET \"Status\" = 'Completed', \"Outcome\" = 'NeedsAnotherVisit', \"CompletedAtUtc\" = now(), \"CompletedByUserId\" = {user} WHERE \"Id\" = {appointment}" },
        { "a completed work order without a summary",
            "UPDATE \"WorkOrders\" SET \"Status\" = 'Completed', \"CompletedAtUtc\" = now(), \"CompletedByUserId\" = {user} WHERE \"Id\" = {workOrder}" },
        { "a negative visit count", "UPDATE \"WorkOrders\" SET \"CompletedVisitCount\" = -1 WHERE \"Id\" = {workOrder}" },
        { "labour over 12 hours", "UPDATE \"LabourEntries\" SET \"EndUtc\" = \"StartUtc\" + interval '13 hours'" },
        { "labour ending before it starts", "UPDATE \"LabourEntries\" SET \"EndUtc\" = \"StartUtc\" - interval '1 minute'" },
        { "a zero quantity", "UPDATE \"MaterialUsages\" SET \"Quantity\" = 0" },
        { "an empty photo", "UPDATE \"JobAttachments\" SET \"FileSizeBytes\" = 0" },
    };

    [Theory]
    [MemberData(nameof(InconsistentUpdates))]
    public async Task TheDatabase_RejectsInconsistentCompletionData(string description, string sql)
    {
        var (workOrderId, appointmentId) = await SaveScheduledWorkOrderAsync(_technician);
        await ChangeAsync(workOrderId, appointmentId, (workOrder, visit) =>
        {
            workOrder.Start(visit, _technicianUserId, MondayNineAmNz);
            workOrder.AddLabour(visit, _technicianUserId, MondayNineAmNz, DuringVisit, null, DuringVisit);
            workOrder.AddMaterial(visit, _technicianUserId, "Trap", 1, "each", DuringVisit);
            workOrder.AddAttachment(visit, _technicianUserId, "a.jpg", "a.jpg", "image/jpeg", 10, null, DuringVisit);
        });

        var statement = sql
            .Replace("{appointment}", $"'{appointmentId}'")
            .Replace("{workOrder}", $"'{workOrderId}'")
            .Replace("{user}", $"'{_technicianUserId}'");

        var error = await Assert.ThrowsAsync<PostgresException>(() => WithDbAsync(db => db.Database.ExecuteSqlRawAsync(statement)));

        Assert.True(error.SqlState == PostgresErrorCodes.CheckViolation, $"{description}: expected a check violation, got {error.SqlState}.");
    }
}
