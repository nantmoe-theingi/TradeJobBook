namespace TradeJobbook.Domain.ServiceRequests;

/// <summary>
/// How the request reached the business before an administrator entered it.
/// </summary>
public enum ServiceRequestSource
{
    Phone = 1,
    Email = 2
}
