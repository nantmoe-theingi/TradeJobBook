namespace TradeJobbook.Domain.WorkOrders;

/// <summary>
/// Draft → Scheduled → InProgress → Completed, with OnHold for a job that needs another visit (OnHold → Scheduled when
/// the next visit is booked). Cancelling an appointment returns a work order to Draft, or to OnHold if it has had an
/// earlier visit. Completed is final. Cancelled is later work.
/// </summary>
public enum WorkOrderStatus
{
    Draft = 1,
    Scheduled = 2,
    InProgress = 3,
    OnHold = 4,
    Completed = 5
}
