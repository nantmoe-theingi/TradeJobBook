using TradeJobbook.Domain.ServiceRequests;

namespace TradeJobbook.Application.ServiceRequests;

public interface IServiceRequestRepository
{
    /// <summary>Adds and saves the service request together with its attachments.</summary>
    Task AddAsync(ServiceRequest serviceRequest, CancellationToken ct);

    /// <summary>The most recent requests first, optionally only those with the given status.</summary>
    Task<IReadOnlyList<ServiceRequestSummary>> ListAsync(ServiceRequestStatus? status, int maxResults, CancellationToken ct);

    Task<ServiceRequestDetails?> GetDetailsAsync(Guid serviceRequestId, CancellationToken ct);

    /// <summary>Where one of the request's photos is stored, or null if the request has no such attachment.</summary>
    Task<ServiceRequestAttachmentFile?> GetAttachmentFileAsync(Guid serviceRequestId, Guid attachmentId, CancellationToken ct);

    /// <summary>
    /// Locks the request's row until the current transaction ends, then loads it for a status change (review or
    /// conversion), so two people can't review or convert the same request at once. Must be called inside a transaction.
    /// </summary>
    Task<ServiceRequest?> GetForUpdateAsync(Guid serviceRequestId, CancellationToken ct);
}
