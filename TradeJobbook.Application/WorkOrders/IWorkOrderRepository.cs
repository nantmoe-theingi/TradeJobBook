using TradeJobbook.Application.Scheduling;
using TradeJobbook.Domain.WorkOrders;

namespace TradeJobbook.Application.WorkOrders;

public interface IWorkOrderRepository
{
    /// <summary>The most recent work orders first, optionally only those with the given status.</summary>
    Task<IReadOnlyList<WorkOrderSummary>> ListAsync(WorkOrderStatus? status, int maxResults, CancellationToken ct);

    Task<WorkOrderDetails?> GetDetailsAsync(Guid workOrderId, CancellationToken ct);

    /// <summary>
    /// Loads the work order for an edit made from a form showing <paramref name="expectedRowVersion"/>.
    /// Throws a ConflictException if the work order has changed since then, and makes saving fail the same way if it
    /// changes before the edit is saved, so one person's edit never silently overwrites another's.
    /// </summary>
    Task<WorkOrder?> GetForEditAsync(Guid workOrderId, uint expectedRowVersion, CancellationToken ct);

    /// <summary>
    /// Locks the work order's row until the current transaction ends, then loads it to schedule, reschedule or cancel
    /// its appointment, so two of those can't run at once. Must be called inside a transaction.
    /// </summary>
    Task<WorkOrder?> GetForSchedulingAsync(Guid workOrderId, CancellationToken ct);

    /// <summary>
    /// Locks the work order's row until the current transaction ends, then loads it with its labour, materials, notes and
    /// photos, for a technician's action. Must be called inside a transaction.
    /// </summary>
    Task<WorkOrder?> GetWithRecordsForUpdateAsync(Guid workOrderId, CancellationToken ct);

    /// <summary>Where one of the work order's photos is stored, or null if it has no such photo.</summary>
    Task<JobPhotoFile?> GetPhotoFileAsync(Guid workOrderId, Guid attachmentId, CancellationToken ct);

    /// <summary>
    /// The work order's labour, materials, notes and photos with who recorded them, oldest first; when
    /// <paramref name="createdUpToUtc"/> is given, only records created up to then.
    /// </summary>
    Task<JobRecordRows> GetJobRecordsAsync(Guid workOrderId, DateTime? createdUpToUtc, CancellationToken ct);

    /// <summary>Adds the work order (with its first status history entry) to the current unit of work.</summary>
    void Add(WorkOrder workOrder);
}
