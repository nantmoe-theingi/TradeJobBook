using TradeJobbook.Domain.Trades;

namespace TradeJobbook.Application.Trades;

public interface ITradeCatalogRepository
{
    /// <summary>Active trade types, for selection lists.</summary>
    Task<IReadOnlyList<TradeType>> ListActiveTradeTypesAsync(CancellationToken ct);

    /// <summary>Active service categories for one trade type, for selection lists.</summary>
    Task<IReadOnlyList<ServiceCategory>> ListActiveCategoriesAsync(Guid tradeTypeId, CancellationToken ct);

    /// <summary>Returns the trade type even if inactive, so the Domain can reject it with a clear message.</summary>
    Task<TradeType?> GetTradeTypeByIdAsync(Guid id, CancellationToken ct);

    /// <summary>Returns the category even if inactive, so the Domain can reject it with a clear message.</summary>
    Task<ServiceCategory?> GetServiceCategoryByIdAsync(Guid id, CancellationToken ct);
}
