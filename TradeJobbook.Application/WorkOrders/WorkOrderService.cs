using TradeJobbook.Application.Audit;
using TradeJobbook.Application.Common;
using TradeJobbook.Application.ServiceRequests;
using TradeJobbook.Application.Trades;
using TradeJobbook.Domain.Audit;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.Trades;
using TradeJobbook.Domain.WorkOrders;

namespace TradeJobbook.Application.WorkOrders;

/// <summary>
/// Scenario 2: Business Owners and Administrators convert reviewed requests into work orders, look them up, and edit
/// them while they are still Draft. Business rules live in the WorkOrder entity.
/// </summary>
public sealed class WorkOrderService
{
    public const int MaxListResults = 200;

    private readonly IServiceRequestRepository _serviceRequestRepository;
    private readonly IWorkOrderRepository _workOrderRepository;
    private readonly ITradeCatalogRepository _tradeCatalogRepository;
    private readonly IWorkOrderNumberGenerator _numberGenerator;
    private readonly IAuditLog _auditLog;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFileStorage _fileStorage;
    private readonly TimeProvider _timeProvider;

    public WorkOrderService(
        IServiceRequestRepository serviceRequestRepository,
        IWorkOrderRepository workOrderRepository,
        ITradeCatalogRepository tradeCatalogRepository,
        IWorkOrderNumberGenerator numberGenerator,
        IAuditLog auditLog,
        IUnitOfWork unitOfWork,
        IFileStorage fileStorage,
        TimeProvider timeProvider)
    {
        _serviceRequestRepository = serviceRequestRepository;
        _workOrderRepository = workOrderRepository;
        _tradeCatalogRepository = tradeCatalogRepository;
        _numberGenerator = numberGenerator;
        _auditLog = auditLog;
        _unitOfWork = unitOfWork;
        _fileStorage = fileStorage;
        _timeProvider = timeProvider;
    }

    public Task<IReadOnlyList<WorkOrderSummary>> ListAsync(WorkOrderStatus? status, CancellationToken ct) =>
        _workOrderRepository.ListAsync(status, MaxListResults, ct);

    /// <exception cref="NotFoundException">No work order has this ID.</exception>
    public async Task<WorkOrderDetails> GetAsync(Guid workOrderId, CancellationToken ct) =>
        await _workOrderRepository.GetDetailsAsync(workOrderId, ct)
            ?? throw new NotFoundException(nameof(WorkOrder), workOrderId);

    /// <summary>Opens one of the work order's job photos, for office staff.</summary>
    /// <exception cref="NotFoundException">No such work order photo, or its file is missing from storage.</exception>
    public async Task<AttachmentDownload> OpenPhotoAsync(Guid workOrderId, Guid attachmentId, CancellationToken ct)
    {
        var file = await _workOrderRepository.GetPhotoFileAsync(workOrderId, attachmentId, ct)
            ?? throw new NotFoundException(nameof(JobAttachment), attachmentId);

        var content = await _fileStorage.OpenReadAsync(file.StoragePath, ct)
            ?? throw new NotFoundException(nameof(JobAttachment), attachmentId);

        return new AttachmentDownload(content, file.ContentType, file.OriginalFileName);
    }

    /// <summary>
    /// Converts a Reviewed request into a Draft work order, in one transaction: creates the work order and its first
    /// status history entry, and marks the request Converted. The request's own details are never changed.
    /// </summary>
    /// <exception cref="NotFoundException">The request, trade type or category does not exist.</exception>
    /// <exception cref="ConflictException">The request is not Reviewed (not yet reviewed, or already converted).</exception>
    public async Task<WorkOrderDetails> ConvertAsync(
        Guid serviceRequestId, ConvertServiceRequestCommand command, Guid actorUserId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        Guid workOrderId;

        await using (var transaction = await _unitOfWork.BeginTransactionAsync(ct))
        {
            var request = await _serviceRequestRepository.GetForUpdateAsync(serviceRequestId, ct)
                ?? throw new NotFoundException(nameof(ServiceRequest), serviceRequestId);

            switch (request.Status)
            {
                case ServiceRequestStatus.New:
                    throw new ConflictException("Review the service request before converting it to a work order.");
                case ServiceRequestStatus.Converted:
                    throw new ConflictException("This service request has already been converted to a work order.");
            }

            var (tradeType, serviceCategory) = await GetTradeAndCategoryAsync(
                command.TradeTypeId ?? request.TradeTypeId, command.ServiceCategoryId ?? request.ServiceCategoryId, ct);

            // Taken only once the request is known to be convertible; a failure after this leaves a gap in the numbers.
            var referenceNumber = await _numberGenerator.NextAsync(ct);

            var workOrder = WorkOrder.ConvertFrom(
                request,
                referenceNumber,
                tradeType,
                serviceCategory,
                command.Priority ?? request.Priority,
                command.Title ?? request.Title,
                command.Description ?? request.Description,
                command.EstimatedDurationMinutes ?? SchedulingRules.DefaultEstimatedDurationMinutes,
                actorUserId,
                _timeProvider.GetUtcNow().UtcDateTime);

            _workOrderRepository.Add(workOrder);
            await _unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            workOrderId = workOrder.Id;
        }

        return await GetAsync(workOrderId, ct);
    }

    /// <summary>
    /// Changes a Draft work order's job details, saved together with a WorkOrderEdited audit event naming the fields
    /// that changed. An edit that changes nothing saves nothing.
    /// </summary>
    /// <exception cref="ConflictException">
    /// The work order is Scheduled, or someone else changed it since <see cref="EditWorkOrderCommand.RowVersion"/>.
    /// </exception>
    public async Task<WorkOrderDetails> EditAsync(Guid workOrderId, EditWorkOrderCommand command, Guid actorUserId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var workOrder = await _workOrderRepository.GetForEditAsync(workOrderId, command.RowVersion, ct)
            ?? throw new NotFoundException(nameof(WorkOrder), workOrderId);

        if (workOrder.Status != WorkOrderStatus.Draft)
        {
            throw new ConflictException("This work order is scheduled. Cancel the appointment first, then edit and reschedule.");
        }

        var (tradeType, serviceCategory) = await GetTradeAndCategoryAsync(command.TradeTypeId, command.ServiceCategoryId, ct);

        var changedFields = workOrder.Edit(
            tradeType, serviceCategory, command.Priority, command.Title, command.Description, command.EstimatedDurationMinutes);

        if (changedFields.Count > 0)
        {
            _auditLog.Add(AuditEvent.Create(
                AuditTargetType.WorkOrder, workOrder.Id, AuditAction.WorkOrderEdited, actorUserId,
                AuditDetails.ChangedFields(changedFields), _timeProvider.GetUtcNow().UtcDateTime));

            // One save writes the edit and its audit event together; it fails if the row version changed meanwhile.
            await _unitOfWork.SaveChangesAsync(ct);
        }

        return await GetAsync(workOrderId, ct);
    }

    private async Task<(TradeType TradeType, ServiceCategory ServiceCategory)> GetTradeAndCategoryAsync(
        Guid tradeTypeId, Guid serviceCategoryId, CancellationToken ct)
    {
        var tradeType = await _tradeCatalogRepository.GetTradeTypeByIdAsync(tradeTypeId, ct)
            ?? throw new NotFoundException(nameof(TradeType), tradeTypeId);

        var serviceCategory = await _tradeCatalogRepository.GetServiceCategoryByIdAsync(serviceCategoryId, ct)
            ?? throw new NotFoundException(nameof(ServiceCategory), serviceCategoryId);

        return (tradeType, serviceCategory);
    }
}
