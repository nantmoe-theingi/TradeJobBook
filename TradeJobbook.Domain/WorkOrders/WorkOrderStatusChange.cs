using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.WorkOrders;

/// <summary>
/// One entry in a work order's status history: who changed the status, when, and from what.
/// Created only by <see cref="WorkOrder"/>; entries are never changed or removed.
/// </summary>
public sealed class WorkOrderStatusChange
{
    public const int NoteMaxLength = 500;

    public Guid Id { get; private set; }
    public Guid WorkOrderId { get; private set; }

    /// <summary>Null for the first entry, when the work order was created.</summary>
    public WorkOrderStatus? FromStatus { get; private set; }

    public WorkOrderStatus ToStatus { get; private set; }
    public DateTime ChangedAtUtc { get; private set; }
    public Guid ChangedByUserId { get; private set; }
    public string? Note { get; private set; }

    // Required by Entity Framework Core when loading from the database.
    private WorkOrderStatusChange()
    {
    }

    internal static WorkOrderStatusChange Create(
        Guid workOrderId,
        WorkOrderStatus? fromStatus,
        WorkOrderStatus toStatus,
        Guid changedByUserId,
        string? note,
        DateTime utcNow)
    {
        return new WorkOrderStatusChange
        {
            Id = Guid.NewGuid(),
            WorkOrderId = Guard.NotEmpty(workOrderId, "Work order"),
            FromStatus = fromStatus,
            ToStatus = toStatus,
            ChangedByUserId = Guard.NotEmpty(changedByUserId, "Changed by"),
            Note = Guard.Optional(note, NoteMaxLength, "Status note"),
            ChangedAtUtc = Guard.Utc(utcNow, "Status change date")
        };
    }
}
