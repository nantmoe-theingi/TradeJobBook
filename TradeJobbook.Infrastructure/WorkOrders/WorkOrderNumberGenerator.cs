using TradeJobbook.Application.Common;
using TradeJobbook.Infrastructure.Persistence;

namespace TradeJobbook.Infrastructure.WorkOrders;

/// <summary>Generates work order reference numbers such as WO-000001 from their own PostgreSQL sequence.</summary>
internal sealed class WorkOrderNumberGenerator : IWorkOrderNumberGenerator
{
    private readonly AppDbContext _dbContext;

    public WorkOrderNumberGenerator(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<string> NextAsync(CancellationToken ct) =>
        ReferenceNumberSequence.NextAsync(_dbContext, AppDbContext.WorkOrderNumberSequence, "WO-", ct);
}
