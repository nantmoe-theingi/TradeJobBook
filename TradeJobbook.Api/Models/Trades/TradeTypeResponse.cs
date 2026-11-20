using TradeJobbook.Application.Trades;

namespace TradeJobbook.Api.Models.Trades;

public sealed record TradeTypeResponse(Guid Id, string Name)
{
    public static TradeTypeResponse From(TradeTypeResult result) => new(result.Id, result.Name);
}
