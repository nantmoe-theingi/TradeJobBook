namespace TradeJobbook.Domain.ServiceRequests;

/// <summary>
/// A request moves New → Reviewed → Converted (it then has a work order). Declining or cancelling is later work.
/// </summary>
public enum ServiceRequestStatus
{
    New = 1,
    Reviewed = 2,
    Converted = 3
}
