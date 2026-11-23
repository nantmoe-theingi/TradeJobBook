using Microsoft.EntityFrameworkCore;
using TradeJobbook.Application.Common;
using TradeJobbook.Application.Scheduling;
using TradeJobbook.Application.WorkOrders;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.WorkOrders;
using TradeJobbook.Infrastructure.Persistence.Configurations;

namespace TradeJobbook.Infrastructure.Persistence.Repositories;

internal sealed class WorkOrderRepository : IWorkOrderRepository
{
    private readonly AppDbContext _dbContext;

    public WorkOrderRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<WorkOrderSummary>> ListAsync(WorkOrderStatus? status, int maxResults, CancellationToken ct)
    {
        var rows = await (
                from workOrder in _dbContext.WorkOrders.AsNoTracking()
                join customer in _dbContext.Customers on workOrder.CustomerId equals customer.Id
                join property in _dbContext.Properties on workOrder.PropertyId equals property.Id
                join tradeType in _dbContext.TradeTypes on workOrder.TradeTypeId equals tradeType.Id
                join category in _dbContext.ServiceCategories on workOrder.ServiceCategoryId equals category.Id
                where status == null || workOrder.Status == status
                orderby workOrder.CreatedAtUtc descending, workOrder.Id
                select new
                {
                    workOrder.Id,
                    workOrder.ReferenceNumber,
                    workOrder.Status,
                    workOrder.Priority,
                    workOrder.Title,
                    customer.FirstName,
                    customer.LastName,
                    customer.CompanyName,
                    property.StreetAddress,
                    property.Suburb,
                    property.City,
                    property.Postcode,
                    TradeTypeName = tradeType.Name,
                    CategoryName = category.Name,
                    workOrder.EstimatedDurationMinutes,
                    workOrder.CreatedAtUtc
                })
            .Take(maxResults)
            .ToListAsync(ct);

        // Each work order's visit to show: the scheduled one, or else the most recent completed one.
        var ids = rows.Select(r => r.Id).ToList();
        var visits = await (
                from appointment in _dbContext.Appointments.AsNoTracking()
                join technician in _dbContext.Technicians on appointment.TechnicianId equals technician.Id
                join user in _dbContext.Users on technician.UserId equals user.Id
                where ids.Contains(appointment.WorkOrderId)
                    && (appointment.Status == AppointmentStatus.Scheduled || appointment.Status == AppointmentStatus.Completed)
                select new { appointment.WorkOrderId, appointment.Status, appointment.StartUtc, appointment.EndUtc, user.DisplayName })
            .ToListAsync(ct);
        var visitByWorkOrder = visits
            .GroupBy(v => v.WorkOrderId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(v => v.Status == AppointmentStatus.Scheduled ? 0 : 1).ThenByDescending(v => v.StartUtc).First());

        return rows
            .Select(r =>
            {
                var visit = visitByWorkOrder.GetValueOrDefault(r.Id);
                return new WorkOrderSummary(
                    r.Id,
                    r.ReferenceNumber,
                    r.Status,
                    r.Priority,
                    r.Title,
                    DisplayFormat.CustomerName(r.FirstName, r.LastName, r.CompanyName),
                    DisplayFormat.Address(r.StreetAddress, r.Suburb, r.City, r.Postcode),
                    r.TradeTypeName,
                    r.CategoryName,
                    r.EstimatedDurationMinutes,
                    r.CreatedAtUtc,
                    visit?.DisplayName,
                    visit?.StartUtc,
                    visit?.EndUtc);
            })
            .ToList();
    }

    public async Task<WorkOrderDetails?> GetDetailsAsync(Guid workOrderId, CancellationToken ct)
    {
        var workOrder = await _dbContext.WorkOrders
            .AsNoTracking()
            .Include(w => w.StatusHistory)
            .SingleOrDefaultAsync(w => w.Id == workOrderId, ct);

        if (workOrder is null)
        {
            return null;
        }

        var rowVersion = await _dbContext.WorkOrders
            .Where(w => w.Id == workOrderId)
            .Select(w => EF.Property<uint>(w, WorkOrderConfiguration.RowVersion))
            .SingleAsync(ct);

        var job = await JobLookups.LoadAsync(
            _dbContext, workOrder.CustomerId, workOrder.PropertyId, workOrder.TradeTypeId, workOrder.ServiceCategoryId, ct);

        var requestReference = await _dbContext.ServiceRequests
            .AsNoTracking()
            .Where(r => r.Id == workOrder.ServiceRequestId)
            .Select(r => r.ReferenceNumber)
            .SingleAsync(ct);

        var history = workOrder.StatusHistory.OrderBy(c => c.ChangedAtUtc).ToList();

        var appointments = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.WorkOrderId == workOrderId)
            .OrderByDescending(a => a.CreatedAtUtc)
            .ToListAsync(ct);
        var technicianIds = appointments.Select(a => a.TechnicianId).Distinct().ToList();
        var technicianUserIds = await _dbContext.Technicians
            .AsNoTracking()
            .Where(t => technicianIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => t.UserId, ct);

        var userNames = await JobLookups.UserNamesAsync(
            _dbContext,
            history.Select(c => (Guid?)c.ChangedByUserId)
                .Append(workOrder.CreatedByUserId)
                .Concat(appointments.SelectMany(a => new[] { (Guid?)a.CreatedByUserId, a.CancelledByUserId, a.CompletedByUserId }))
                .Concat(technicianUserIds.Values.Select(id => (Guid?)id))
                .Append(workOrder.StartedByUserId)
                .Append(workOrder.CompletedByUserId),
            ct);
        string? NameOrNull(Guid? userId) => userId is { } id ? userNames.GetValueOrDefault(id, string.Empty) : null;

        AppointmentResult ToResult(Appointment a) => new(
            a.Id,
            a.TechnicianId,
            userNames.GetValueOrDefault(technicianUserIds.GetValueOrDefault(a.TechnicianId), string.Empty),
            a.StartUtc,
            a.EndUtc,
            a.DurationMinutes,
            a.Status,
            a.CreatedAtUtc,
            a.CreatedByUserId,
            userNames.GetValueOrDefault(a.CreatedByUserId, string.Empty),
            a.CancelledAtUtc,
            a.CancelledByUserId,
            NameOrNull(a.CancelledByUserId),
            a.CancellationReason,
            a.Outcome,
            a.OutcomeReason,
            a.CompletedAtUtc,
            a.CompletedByUserId,
            NameOrNull(a.CompletedByUserId));

        // The office sees every visit's records.
        var records = await GetJobRecordsAsync(workOrderId, createdUpToUtc: null, ct);
        var workDone = new WorkDoneResult(
            workOrder.StartedAtUtc,
            NameOrNull(workOrder.StartedByUserId),
            workOrder.CompletedAtUtc,
            NameOrNull(workOrder.CompletedByUserId),
            workOrder.CompletionSummary,
            (int)records.Labour.Sum(r => (r.Data.EndUtc - r.Data.StartUtc).TotalMinutes),
            records.Labour.Select(r => new LabourRecord(
                r.Id, r.AppointmentId, r.Data.StartUtc, r.Data.EndUtc, r.Data.Note, r.RecordedByName, r.CreatedAtUtc, IsOwn: false)).ToList(),
            records.Materials.Select(r => new MaterialRecord(
                r.Id, r.AppointmentId, r.Data.Description, r.Data.Quantity, r.Data.Unit, r.RecordedByName, r.CreatedAtUtc, IsOwn: false)).ToList(),
            records.Notes.Select(r => new NoteRecord(r.Id, r.AppointmentId, r.Data, r.RecordedByName, r.CreatedAtUtc)).ToList(),
            records.Photos.Select(r => new PhotoRecord(
                r.Id, r.AppointmentId, r.Data.OriginalFileName, r.Data.ContentType, r.Data.FileSizeBytes, r.Data.Caption,
                r.RecordedByName, r.CreatedAtUtc, IsOwn: false)).ToList());

        return new WorkOrderDetails(
            workOrder.Id,
            workOrder.ReferenceNumber,
            workOrder.Status,
            workOrder.Priority,
            workOrder.Title,
            workOrder.Description,
            workOrder.EstimatedDurationMinutes,
            job.TradeType,
            job.ServiceCategory,
            job.Customer,
            job.Property,
            workOrder.ServiceRequestId,
            requestReference,
            workOrder.CreatedAtUtc,
            workOrder.CreatedByUserId,
            userNames.GetValueOrDefault(workOrder.CreatedByUserId, string.Empty),
            rowVersion,
            history
                .Select(c => new WorkOrderStatusChangeResult(
                    c.FromStatus, c.ToStatus, c.ChangedAtUtc, c.ChangedByUserId,
                    userNames.GetValueOrDefault(c.ChangedByUserId, string.Empty), c.Note))
                .ToList(),
            appointments.Where(a => a.Status == AppointmentStatus.Scheduled).Select(ToResult).SingleOrDefault(),
            appointments.Where(a => a.Status == AppointmentStatus.Cancelled).Select(ToResult).ToList(),
            appointments.Where(a => a.Status == AppointmentStatus.Completed).OrderByDescending(a => a.StartUtc).Select(ToResult).ToList(),
            workDone);
    }

    public async Task<WorkOrder?> GetForEditAsync(Guid workOrderId, uint expectedRowVersion, CancellationToken ct)
    {
        var workOrder = await _dbContext.WorkOrders.SingleOrDefaultAsync(w => w.Id == workOrderId, ct);

        if (workOrder is null)
        {
            return null;
        }

        // The loaded row version is also the one EF Core checks when saving, so a change made after this point makes
        // the save fail (and UnitOfWork reports it as a conflict).
        var loadedRowVersion = _dbContext.Entry(workOrder).Property<uint>(WorkOrderConfiguration.RowVersion).CurrentValue;

        if (loadedRowVersion != expectedRowVersion)
        {
            throw new ConflictException(UnitOfWork.ConcurrencyConflictMessage);
        }

        return workOrder;
    }

    public async Task<WorkOrder?> GetForSchedulingAsync(Guid workOrderId, CancellationToken ct)
    {
        // Row lock held until the surrounding transaction commits or rolls back.
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM \"WorkOrders\" WHERE \"Id\" = {workOrderId} FOR UPDATE", ct);

        return await _dbContext.WorkOrders.SingleOrDefaultAsync(w => w.Id == workOrderId, ct);
    }

    public async Task<WorkOrder?> GetWithRecordsForUpdateAsync(Guid workOrderId, CancellationToken ct)
    {
        // Row lock held until the surrounding transaction commits or rolls back.
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM \"WorkOrders\" WHERE \"Id\" = {workOrderId} FOR UPDATE", ct);

        return await _dbContext.WorkOrders
            .AsSplitQuery()
            .Include(w => w.LabourEntries)
            .Include(w => w.MaterialUsages)
            .Include(w => w.Notes)
            .Include(w => w.Attachments)
            .SingleOrDefaultAsync(w => w.Id == workOrderId, ct);
    }

    public async Task<JobRecordRows> GetJobRecordsAsync(Guid workOrderId, DateTime? createdUpToUtc, CancellationToken ct)
    {
        // Records saved together (such as several photos in one upload) share a time; the ID keeps their order stable.

        var labour = await _dbContext.LabourEntries.AsNoTracking()
            .Where(e => e.WorkOrderId == workOrderId && (createdUpToUtc == null || e.CreatedAtUtc <= createdUpToUtc))
            .OrderBy(e => e.StartUtc).ThenBy(e => e.CreatedAtUtc).ThenBy(e => e.Id)
            .ToListAsync(ct);
        var materials = await _dbContext.MaterialUsages.AsNoTracking()
            .Where(m => m.WorkOrderId == workOrderId && (createdUpToUtc == null || m.CreatedAtUtc <= createdUpToUtc))
            .OrderBy(m => m.CreatedAtUtc).ThenBy(m => m.Id)
            .ToListAsync(ct);
        var notes = await _dbContext.JobNotes.AsNoTracking()
            .Where(n => n.WorkOrderId == workOrderId && (createdUpToUtc == null || n.CreatedAtUtc <= createdUpToUtc))
            .OrderBy(n => n.CreatedAtUtc).ThenBy(n => n.Id)
            .ToListAsync(ct);
        var photos = await _dbContext.JobAttachments.AsNoTracking()
            .Where(a => a.WorkOrderId == workOrderId && (createdUpToUtc == null || a.CreatedAtUtc <= createdUpToUtc))
            .OrderBy(a => a.CreatedAtUtc).ThenBy(a => a.Id)
            .ToListAsync(ct);

        var names = await JobLookups.UserNamesAsync(
            _dbContext,
            labour.Select(e => (Guid?)e.CreatedByUserId)
                .Concat(materials.Select(m => (Guid?)m.CreatedByUserId))
                .Concat(notes.Select(n => (Guid?)n.CreatedByUserId))
                .Concat(photos.Select(a => (Guid?)a.CreatedByUserId)),
            ct);
        string NameOf(Guid userId) => names.GetValueOrDefault(userId, string.Empty);

        return new JobRecordRows(
            labour.Select(e => new JobRecordRow<LabourEntryData>(
                e.Id, e.AppointmentId, new LabourEntryData(e.StartUtc, e.EndUtc, e.Note), e.CreatedByUserId, NameOf(e.CreatedByUserId), e.CreatedAtUtc)).ToList(),
            materials.Select(m => new JobRecordRow<MaterialUsageData>(
                m.Id, m.AppointmentId, new MaterialUsageData(m.Description, m.Quantity, m.Unit), m.CreatedByUserId, NameOf(m.CreatedByUserId), m.CreatedAtUtc)).ToList(),
            notes.Select(n => new JobRecordRow<string>(
                n.Id, n.AppointmentId, n.Text, n.CreatedByUserId, NameOf(n.CreatedByUserId), n.CreatedAtUtc)).ToList(),
            photos.Select(a => new JobRecordRow<PhotoData>(
                a.Id, a.AppointmentId, new PhotoData(a.OriginalFileName, a.ContentType, a.FileSizeBytes, a.Caption),
                a.CreatedByUserId, NameOf(a.CreatedByUserId), a.CreatedAtUtc)).ToList());
    }

    public Task<JobPhotoFile?> GetPhotoFileAsync(Guid workOrderId, Guid attachmentId, CancellationToken ct) =>
        _dbContext.JobAttachments
            .AsNoTracking()
            .Where(a => a.Id == attachmentId && a.WorkOrderId == workOrderId)
            .Select(a => new JobPhotoFile(a.StoragePath, a.ContentType, a.OriginalFileName, a.CreatedAtUtc))
            .SingleOrDefaultAsync(ct);

    public void Add(WorkOrder workOrder)
    {
        ArgumentNullException.ThrowIfNull(workOrder);

        _dbContext.WorkOrders.Add(workOrder);
    }
}
