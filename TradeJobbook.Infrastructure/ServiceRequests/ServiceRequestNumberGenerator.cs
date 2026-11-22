using TradeJobbook.Application.Common;
using TradeJobbook.Infrastructure.Persistence;

namespace TradeJobbook.Infrastructure.ServiceRequests;

/// <summary>Generates service request reference numbers such as SR-000001 from a PostgreSQL sequence.</summary>
internal sealed class ServiceRequestNumberGenerator : IServiceRequestNumberGenerator
{
    private readonly AppDbContext _dbContext;

    public ServiceRequestNumberGenerator(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<string> NextAsync(CancellationToken ct) =>
        ReferenceNumberSequence.NextAsync(_dbContext, AppDbContext.ServiceRequestNumberSequence, "SR-", ct);
}
