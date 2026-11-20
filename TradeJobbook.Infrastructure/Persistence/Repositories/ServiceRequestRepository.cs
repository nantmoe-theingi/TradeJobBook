using TradeJobbook.Application.ServiceRequests;
using TradeJobbook.Domain.ServiceRequests;

namespace TradeJobbook.Infrastructure.Persistence.Repositories;

internal sealed class ServiceRequestRepository : IServiceRequestRepository
{
    private readonly AppDbContext _dbContext;

    public ServiceRequestRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(ServiceRequest serviceRequest, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(serviceRequest);

        // Adding the request also adds its attachments (via the Attachments navigation).
        // A single SaveChanges runs in one transaction, so either everything is saved or nothing is.
        _dbContext.ServiceRequests.Add(serviceRequest);
        await _dbContext.SaveChangesAsync(ct);
    }
}
