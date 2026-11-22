namespace TradeJobbook.Domain.WorkOrders;

/// <summary>
/// Scenario 2 statuses. Draft means not yet scheduled; cancelling the appointment returns a work order to Draft.
/// Scenario 3 adds the in-progress and completed statuses; Cancelled and On Hold are later work.
/// </summary>
public enum WorkOrderStatus
{
    Draft = 1,
    Scheduled = 2
}
