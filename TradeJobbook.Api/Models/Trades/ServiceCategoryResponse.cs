using TradeJobbook.Application.Trades;

namespace TradeJobbook.Api.Models.Trades;

public sealed record ServiceCategoryResponse(Guid Id, Guid TradeTypeId, string Name)
{
    public static ServiceCategoryResponse From(ServiceCategoryResult result) =>
        new(result.Id, result.TradeTypeId, result.Name);
}
