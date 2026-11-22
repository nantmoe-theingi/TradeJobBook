using TradeJobbook.Application.Common;
using TradeJobbook.Domain.ServiceRequests;

namespace TradeJobbook.Application.ServiceRequests;

/// <summary>
/// Scenario 2: Business Owners and Administrators look through incoming requests, open one with its photos, and mark
/// it reviewed. Converting a reviewed request into a work order is in <see cref="WorkOrders.WorkOrderService"/>.
/// </summary>
public sealed class ServiceRequestReviewService
{
    /// <summary>The inbox shows the most recent requests; at 20–30 a week this covers several months.</summary>
    public const int MaxListResults = 200;

    private readonly IServiceRequestRepository _serviceRequestRepository;
    private readonly IFileStorage _fileStorage;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public ServiceRequestReviewService(
        IServiceRequestRepository serviceRequestRepository,
        IFileStorage fileStorage,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _serviceRequestRepository = serviceRequestRepository;
        _fileStorage = fileStorage;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public Task<IReadOnlyList<ServiceRequestSummary>> ListAsync(ServiceRequestStatus? status, CancellationToken ct) =>
        _serviceRequestRepository.ListAsync(status, MaxListResults, ct);

    /// <exception cref="NotFoundException">No request has this ID.</exception>
    public async Task<ServiceRequestDetails> GetAsync(Guid serviceRequestId, CancellationToken ct) =>
        await _serviceRequestRepository.GetDetailsAsync(serviceRequestId, ct)
            ?? throw new NotFoundException(nameof(ServiceRequest), serviceRequestId);

    /// <summary>Opens one of the request's photos.</summary>
    /// <exception cref="NotFoundException">The request has no such attachment, or its file is missing from storage.</exception>
    public async Task<AttachmentDownload> OpenAttachmentAsync(Guid serviceRequestId, Guid attachmentId, CancellationToken ct)
    {
        var file = await _serviceRequestRepository.GetAttachmentFileAsync(serviceRequestId, attachmentId, ct)
            ?? throw new NotFoundException(nameof(ServiceRequestAttachment), attachmentId);

        var content = await _fileStorage.OpenReadAsync(file.StoragePath, ct)
            ?? throw new NotFoundException(nameof(ServiceRequestAttachment), attachmentId);

        return new AttachmentDownload(content, file.ContentType, file.OriginalFileName);
    }

    /// <summary>Marks a New request as reviewed, recording who reviewed it and when, with an optional note.</summary>
    /// <exception cref="ConflictException">The request has already been reviewed or converted.</exception>
    public async Task<ServiceRequestDetails> ReviewAsync(Guid serviceRequestId, string? note, Guid actorUserId, CancellationToken ct)
    {
        await using (var transaction = await _unitOfWork.BeginTransactionAsync(ct))
        {
            var request = await _serviceRequestRepository.GetForUpdateAsync(serviceRequestId, ct)
                ?? throw new NotFoundException(nameof(ServiceRequest), serviceRequestId);

            if (request.Status != ServiceRequestStatus.New)
            {
                throw new ConflictException($"This service request has already been {request.Status.ToString().ToLowerInvariant()}.");
            }

            request.MarkReviewed(actorUserId, note, _timeProvider.GetUtcNow().UtcDateTime);

            await _unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        return await GetAsync(serviceRequestId, ct);
    }
}
