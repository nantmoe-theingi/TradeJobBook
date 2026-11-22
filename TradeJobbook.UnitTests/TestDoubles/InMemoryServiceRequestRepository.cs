using TradeJobbook.Application.ServiceRequests;
using TradeJobbook.Domain.ServiceRequests;

namespace TradeJobbook.UnitTests.TestDoubles;

/// <summary>Keeps saved service requests in a list. Can be told to fail, to test cleanup.</summary>
public sealed class InMemoryServiceRequestRepository : IServiceRequestRepository
{
    public List<ServiceRequest> Saved { get; } = new();
    public int AddCallCount { get; private set; }

    /// <summary>When set, AddAsync throws this exception instead of saving.</summary>
    public Exception? FailWith { get; set; }

    public Task AddAsync(ServiceRequest serviceRequest, CancellationToken ct)
    {
        AddCallCount++;

        if (FailWith is not null)
        {
            throw FailWith;
        }

        Saved.Add(serviceRequest);
        return Task.CompletedTask;
    }

    // The read and review operations below aren't used by the Scenario 1 tests that use this double.

    public Task<IReadOnlyList<ServiceRequestSummary>> ListAsync(ServiceRequestStatus? status, int maxResults, CancellationToken ct) =>
        throw new NotSupportedException();

    public Task<ServiceRequestDetails?> GetDetailsAsync(Guid serviceRequestId, CancellationToken ct) =>
        throw new NotSupportedException();

    public Task<ServiceRequestAttachmentFile?> GetAttachmentFileAsync(Guid serviceRequestId, Guid attachmentId, CancellationToken ct) =>
        throw new NotSupportedException();

    public Task<ServiceRequest?> GetForUpdateAsync(Guid serviceRequestId, CancellationToken ct) =>
        Task.FromResult(Saved.SingleOrDefault(r => r.Id == serviceRequestId));
}
