using TradeJobbook.Domain.ServiceRequests;

namespace TradeJobbook.Application.ServiceRequests;

public interface IServiceRequestRepository
{
    /// <summary>Adds and saves the service request together with its attachments.</summary>
    Task AddAsync(ServiceRequest serviceRequest, CancellationToken ct);
}
