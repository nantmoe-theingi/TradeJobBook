using Microsoft.EntityFrameworkCore;
using TradeJobbook.Application.Trades;
using TradeJobbook.Domain.Trades;

namespace TradeJobbook.Infrastructure.Persistence.Repositories;

internal sealed class TradeCatalogRepository : ITradeCatalogRepository
{
    private readonly AppDbContext _dbContext;

    public TradeCatalogRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<TradeType>> ListActiveTradeTypesAsync(CancellationToken ct)
    {
        return await _dbContext.TradeTypes
            .AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.Name)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ServiceCategory>> ListActiveCategoriesAsync(Guid tradeTypeId, CancellationToken ct)
    {
        // Categories under an inactive trade type are not offered for selection either.
        return await _dbContext.ServiceCategories
            .AsNoTracking()
            .Where(c => c.TradeTypeId == tradeTypeId
                && c.IsActive
                && _dbContext.TradeTypes.Any(t => t.Id == tradeTypeId && t.IsActive))
            .OrderBy(c => c.Name)
            .ToListAsync(ct);
    }

    public Task<TradeType?> GetTradeTypeByIdAsync(Guid id, CancellationToken ct)
    {
        return _dbContext.TradeTypes
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id, ct);
    }

    public Task<ServiceCategory?> GetServiceCategoryByIdAsync(Guid id, CancellationToken ct)
    {
        return _dbContext.ServiceCategories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, ct);
    }
}
