using Microsoft.EntityFrameworkCore;
using TradeJobbook.Application.Common;
using TradeJobbook.Application.ServiceRequests;
using TradeJobbook.Domain.ServiceRequests;

namespace TradeJobbook.Infrastructure.Persistence.Repositories;

internal sealed class ServiceRequestRepository : IServiceRequestRepository
{
    private readonly AppDbContext _dbContext;

    public ServiceRequestRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(ServiceRequest serviceRequest, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(serviceRequest);

        // Adding the request also adds its attachments (via the Attachments navigation).
        // A single SaveChanges runs in one transaction, so either everything is saved or nothing is.
        _dbContext.ServiceRequests.Add(serviceRequest);
        await _dbContext.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ServiceRequestSummary>> ListAsync(
        ServiceRequestStatus? status, int maxResults, CancellationToken ct)
    {
        var rows = await (
                from request in _dbContext.ServiceRequests.AsNoTracking()
                join customer in _dbContext.Customers on request.CustomerId equals customer.Id
                join property in _dbContext.Properties on request.PropertyId equals property.Id
                join tradeType in _dbContext.TradeTypes on request.TradeTypeId equals tradeType.Id
                join category in _dbContext.ServiceCategories on request.ServiceCategoryId equals category.Id
                where status == null || request.Status == status
                orderby request.CreatedAtUtc descending, request.Id
                select new
                {
                    request.Id,
                    request.ReferenceNumber,
                    request.Status,
                    request.Priority,
                    request.Title,
                    customer.FirstName,
                    customer.LastName,
                    customer.CompanyName,
                    property.StreetAddress,
                    property.Suburb,
                    property.City,
                    property.Postcode,
                    TradeTypeName = tradeType.Name,
                    CategoryName = category.Name,
                    request.PreferredServiceDate,
                    AttachmentCount = request.Attachments.Count(),
                    request.CreatedAtUtc
                })
            .Take(maxResults)
            .ToListAsync(ct);

        return rows
            .Select(r => new ServiceRequestSummary(
                r.Id,
                r.ReferenceNumber,
                r.Status,
                r.Priority,
                r.Title,
                DisplayFormat.CustomerName(r.FirstName, r.LastName, r.CompanyName),
                DisplayFormat.Address(r.StreetAddress, r.Suburb, r.City, r.Postcode),
                r.TradeTypeName,
                r.CategoryName,
                r.PreferredServiceDate,
                r.AttachmentCount,
                r.CreatedAtUtc))
            .ToList();
    }

    public async Task<ServiceRequestDetails?> GetDetailsAsync(Guid serviceRequestId, CancellationToken ct)
    {
        var request = await _dbContext.ServiceRequests
            .AsNoTracking()
            .Include(r => r.Attachments)
            .SingleOrDefaultAsync(r => r.Id == serviceRequestId, ct);

        if (request is null)
        {
            return null;
        }

        var job = await JobLookups.LoadAsync(
            _dbContext, request.CustomerId, request.PropertyId, request.TradeTypeId, request.ServiceCategoryId, ct);

        var userNames = await JobLookups.UserNamesAsync(
            _dbContext, new[] { request.ReviewedByUserId, request.ConvertedByUserId }, ct);

        var workOrder = await _dbContext.WorkOrders
            .AsNoTracking()
            .Where(w => w.ServiceRequestId == request.Id)
            .Select(w => new { w.Id, w.ReferenceNumber })
            .SingleOrDefaultAsync(ct);

        var review = request is { ReviewedAtUtc: { } reviewedAt, ReviewedByUserId: { } reviewerId }
            ? new ServiceRequestReviewInfo(reviewedAt, reviewerId, userNames.GetValueOrDefault(reviewerId, string.Empty), request.ReviewNote)
            : null;

        var conversion = request is { ConvertedAtUtc: { } convertedAt, ConvertedByUserId: { } converterId } && workOrder is not null
            ? new ServiceRequestConversionInfo(
                convertedAt, converterId, userNames.GetValueOrDefault(converterId, string.Empty), workOrder.Id, workOrder.ReferenceNumber)
            : null;

        return new ServiceRequestDetails(
            request.Id,
            request.ReferenceNumber,
            request.Status,
            request.Priority,
            request.Source,
            request.Title,
            request.Description,
            request.PreferredServiceDate,
            request.CreatedAtUtc,
            job.Customer,
            job.Property,
            job.TradeType,
            job.ServiceCategory,
            request.Attachments
                .OrderBy(a => a.UploadedAtUtc)
                .Select(a => new ServiceRequestAttachmentResult(a.Id, a.OriginalFileName, a.ContentType, a.FileSizeBytes, a.UploadedAtUtc))
                .ToList(),
            review,
            conversion);
    }

    public Task<ServiceRequestAttachmentFile?> GetAttachmentFileAsync(Guid serviceRequestId, Guid attachmentId, CancellationToken ct) =>
        _dbContext.ServiceRequestAttachments
            .AsNoTracking()
            .Where(a => a.Id == attachmentId && a.ServiceRequestId == serviceRequestId)
            .Select(a => new ServiceRequestAttachmentFile(a.StoragePath, a.ContentType, a.OriginalFileName))
            .SingleOrDefaultAsync(ct);

    public async Task<ServiceRequest?> GetForUpdateAsync(Guid serviceRequestId, CancellationToken ct)
    {
        // Row lock held until the surrounding transaction commits or rolls back.
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM \"ServiceRequests\" WHERE \"Id\" = {serviceRequestId} FOR UPDATE", ct);

        return await _dbContext.ServiceRequests.SingleOrDefaultAsync(r => r.Id == serviceRequestId, ct);
    }
}
