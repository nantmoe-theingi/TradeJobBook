namespace TradeJobbook.Application.Trades;

/// <summary>
/// Provides the trade type and service category selection lists for Scenario 1.
/// </summary>
public sealed class TradeCatalogService
{
    private readonly ITradeCatalogRepository _tradeCatalogRepository;

    public TradeCatalogService(ITradeCatalogRepository tradeCatalogRepository)
    {
        _tradeCatalogRepository = tradeCatalogRepository;
    }

    public async Task<IReadOnlyList<TradeTypeResult>> ListActiveTradeTypesAsync(CancellationToken ct)
    {
        var tradeTypes = await _tradeCatalogRepository.ListActiveTradeTypesAsync(ct);

        return tradeTypes.Select(TradeTypeResult.From).ToList();
    }

    public async Task<IReadOnlyList<ServiceCategoryResult>> ListActiveCategoriesAsync(Guid tradeTypeId, CancellationToken ct)
    {
        var categories = await _tradeCatalogRepository.ListActiveCategoriesAsync(tradeTypeId, ct);

        return categories.Select(ServiceCategoryResult.From).ToList();
    }
}
