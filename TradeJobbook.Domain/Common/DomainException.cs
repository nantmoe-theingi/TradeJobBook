namespace TradeJobbook.Domain.Common;

/// <summary>
/// Thrown when an operation would put a domain entity into an invalid state.
/// </summary>
public sealed class DomainException : Exception
{
    public DomainException(string message) : base(message)
    {
    }
}
