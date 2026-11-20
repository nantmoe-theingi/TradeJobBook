using TradeJobbook.Domain.Trades;

namespace TradeJobbook.Application.Trades;

public sealed record TradeTypeResult(Guid Id, string Name)
{
    internal static TradeTypeResult From(TradeType tradeType) => new(tradeType.Id, tradeType.Name);
}
