using TradeJobbook.Application.Trades;
using TradeJobbook.Domain.Trades;

namespace TradeJobbook.UnitTests.TestDoubles;

/// <summary>Keeps trade types and categories in lists, following the same active/inactive rules as the real repository.</summary>
public sealed class InMemoryTradeCatalogRepository : ITradeCatalogRepository
{
    public List<TradeType> TradeTypes { get; } = new();
    public List<ServiceCategory> Categories { get; } = new();
    public Guid? LastCategoryListTradeTypeId { get; private set; }

    public Task<IReadOnlyList<TradeType>> ListActiveTradeTypesAsync(CancellationToken ct)
    {
        IReadOnlyList<TradeType> results = TradeTypes.Where(t => t.IsActive).ToList();
        return Task.FromResult(results);
    }

    public Task<IReadOnlyList<ServiceCategory>> ListActiveCategoriesAsync(Guid tradeTypeId, CancellationToken ct)
    {
        LastCategoryListTradeTypeId = tradeTypeId;

        IReadOnlyList<ServiceCategory> results = Categories
            .Where(c => c.TradeTypeId == tradeTypeId && c.IsActive)
            .ToList();
        return Task.FromResult(results);
    }

    // Like the real repository, ID lookups return inactive records too.
    public Task<TradeType?> GetTradeTypeByIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(TradeTypes.FirstOrDefault(t => t.Id == id));

    public Task<ServiceCategory?> GetServiceCategoryByIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Categories.FirstOrDefault(c => c.Id == id));
}
