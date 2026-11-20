namespace TradeJobbook.Application.Common;

public interface IServiceRequestNumberGenerator
{
    /// <summary>
    /// Returns the next unique service request reference number. Must be safe when requests are created at the same time.
    /// </summary>
    Task<string> NextAsync(CancellationToken ct);
}
