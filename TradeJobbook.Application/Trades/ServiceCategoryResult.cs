using TradeJobbook.Domain.Trades;

namespace TradeJobbook.Application.Trades;

public sealed record ServiceCategoryResult(Guid Id, Guid TradeTypeId, string Name)
{
    internal static ServiceCategoryResult From(ServiceCategory category) =>
        new(category.Id, category.TradeTypeId, category.Name);
}
