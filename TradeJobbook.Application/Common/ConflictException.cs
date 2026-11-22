namespace TradeJobbook.Application.Common;

/// <summary>
/// Thrown when a request is valid on its own but conflicts with the current state of the data,
/// for example an email address that already has an account.
/// </summary>
public sealed class ConflictException : Exception
{
    public ConflictException(string message) : base(message)
    {
    }
}
