using TradeJobbook.Application.Audit;
using TradeJobbook.Application.Common;
using TradeJobbook.Domain.Audit;
using TradeJobbook.Domain.WorkOrders;

namespace TradeJobbook.Application.Costing;

/// <summary>
/// Scenario 4: the money figures the office enters on a completed work order: the customer charge, a unit cost on each
/// material line, and travel and other costs. Business Owners and Administrators (enforced by the API).
/// </summary>
/// <remarks>
/// Each change runs in one transaction that locks the work order's row, and is audited in that transaction with the
/// old and new amounts (never descriptions). Setting a value to what it already is changes and audits nothing. The
/// results:
/// <list type="bullet">
/// <item>an unknown work order, material line or cost line: <see cref="NotFoundException"/>;</item>
/// <item>a work order that isn't Completed: <see cref="ConflictException"/>;</item>
/// <item>invalid values, or more than 50 cost lines: DomainException, from the domain.</item>
/// </list>
/// Every change returns the updated costing.
/// </remarks>
public sealed class JobCostingService
{
    public const string NotCompletedMessage = "Charges and costs can only be entered once the job is completed.";

    private readonly ICostingRepository _costingRepository;
    private readonly IAuditLog _auditLog;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public JobCostingService(
        ICostingRepository costingRepository, IAuditLog auditLog, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    {
        _costingRepository = costingRepository;
        _auditLog = auditLog;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    /// <summary>The work order's costing inputs, in any status (empty until it is completed).</summary>
    /// <exception cref="NotFoundException">The work order does not exist.</exception>
    public async Task<WorkOrderCostingResult> GetAsync(Guid workOrderId, CancellationToken ct) =>
        await _costingRepository.GetWorkOrderCostingAsync(workOrderId, ct)
            ?? throw new NotFoundException(nameof(WorkOrder), workOrderId);

    public Task<WorkOrderCostingResult> SetCustomerChargeAsync(Guid workOrderId, decimal amount, Guid actorUserId, CancellationToken ct) =>
        ChangeAsync(workOrderId, actorUserId, ct, (workOrder, utcNow) =>
        {
            var change = workOrder.SetCustomerCharge(amount, actorUserId, utcNow);
            return change.HasChanged ? (AuditAction.CustomerChargeSet, AuditDetails.CustomerChargeSet(change)) : null;
        });

    public Task<WorkOrderCostingResult> SetMaterialUnitCostAsync(
        Guid workOrderId, Guid materialUsageId, decimal unitCost, Guid actorUserId, CancellationToken ct) =>
        ChangeAsync(workOrderId, actorUserId, ct, (workOrder, utcNow) =>
        {
            var change = workOrder.SetMaterialUnitCost(materialUsageId, unitCost, actorUserId, utcNow)
                ?? throw new NotFoundException(nameof(MaterialUsage), materialUsageId);
            return change.HasChanged
                ? (AuditAction.MaterialUnitCostSet, AuditDetails.MaterialUnitCostSet(materialUsageId, change))
                : null;
        });

    public Task<WorkOrderCostingResult> AddCostAsync(Guid workOrderId, JobCostInput input, Guid actorUserId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);

        return ChangeAsync(workOrderId, actorUserId, ct, (workOrder, utcNow) =>
        {
            var added = workOrder.AddCost(input.Type, input.Description, input.Amount, actorUserId, utcNow);
            return (AuditAction.JobCostAdded, AuditDetails.JobCostLine(added));
        });
    }

    public Task<WorkOrderCostingResult> ChangeCostAsync(
        Guid workOrderId, Guid jobCostId, JobCostInput input, Guid actorUserId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);

        return ChangeAsync(workOrderId, actorUserId, ct, (workOrder, utcNow) =>
        {
            var change = workOrder.ChangeCost(jobCostId, input.Type, input.Description, input.Amount, actorUserId, utcNow)
                ?? throw new NotFoundException(nameof(JobCost), jobCostId);
            return change.HasChanges ? (AuditAction.JobCostChanged, AuditDetails.JobCostChanged(jobCostId, change)) : null;
        });
    }

    public Task<WorkOrderCostingResult> DeleteCostAsync(Guid workOrderId, Guid jobCostId, Guid actorUserId, CancellationToken ct) =>
        ChangeAsync(workOrderId, actorUserId, ct, (workOrder, _) =>
        {
            var deleted = workOrder.DeleteCost(jobCostId) ?? throw new NotFoundException(nameof(JobCost), jobCostId);
            return (AuditAction.JobCostDeleted, AuditDetails.JobCostLine(deleted));
        });

    /// <summary>
    /// Locks and loads the work order, checks it is completed, applies the change and saves it with its audit event.
    /// The change returns null when nothing changed, so nothing is saved or audited.
    /// </summary>
    private async Task<WorkOrderCostingResult> ChangeAsync(
        Guid workOrderId,
        Guid actorUserId,
        CancellationToken ct,
        Func<WorkOrder, DateTime, (AuditAction Action, string Details)?> change)
    {
        await using (var transaction = await _unitOfWork.BeginTransactionAsync(ct))
        {
            var workOrder = await _costingRepository.GetWorkOrderForCostingAsync(workOrderId, ct)
                ?? throw new NotFoundException(nameof(WorkOrder), workOrderId);

            if (workOrder.Status != WorkOrderStatus.Completed)
            {
                throw new ConflictException(NotCompletedMessage);
            }

            var utcNow = _timeProvider.GetUtcNow().UtcDateTime;

            if (change(workOrder, utcNow) is { } audit)
            {
                _auditLog.Add(AuditEvent.Create(AuditTargetType.WorkOrder, workOrder.Id, audit.Action, actorUserId, audit.Details, utcNow));

                await _unitOfWork.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }
        }

        return await GetAsync(workOrderId, ct);
    }
}
