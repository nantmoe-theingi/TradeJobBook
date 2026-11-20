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
}
