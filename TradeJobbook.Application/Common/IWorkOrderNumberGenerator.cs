namespace TradeJobbook.Application.Common;

public interface IWorkOrderNumberGenerator
{
    /// <summary>
    /// Returns the next unique work order reference number (WO-000001). Must be safe when work orders are created at
    /// the same time.
    /// </summary>
    Task<string> NextAsync(CancellationToken ct);
}
