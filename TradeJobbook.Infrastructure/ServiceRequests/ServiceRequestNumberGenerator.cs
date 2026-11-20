using Microsoft.EntityFrameworkCore;
using TradeJobbook.Application.Common;
using TradeJobbook.Infrastructure.Persistence;

namespace TradeJobbook.Infrastructure.ServiceRequests;

/// <summary>
/// Generates reference numbers such as SR-000001 from a PostgreSQL sequence.
/// </summary>
/// <remarks>
/// PostgreSQL's nextval() is atomic: concurrent callers always receive different values, even across
/// separate connections and transactions. Values are never reused, so a failed save leaves a gap
/// in the numbering rather than a duplicate.
/// </remarks>
internal sealed class ServiceRequestNumberGenerator : IServiceRequestNumberGenerator
{
    private const string Prefix = "SR-";

    private readonly AppDbContext _dbContext;

    public ServiceRequestNumberGenerator(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<string> NextAsync(CancellationToken ct)
    {
        var nextValue = await _dbContext.Database
            .SqlQueryRaw<long>($"SELECT nextval('{AppDbContext.ServiceRequestNumberSequence}') AS \"Value\"")
            .SingleAsync(ct);

        // At least six digits; numbers beyond 999999 simply grow longer (SR-1000000).
        return $"{Prefix}{nextValue:D6}";
    }
}
