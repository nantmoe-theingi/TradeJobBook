using TradeJobbook.Application.Properties;

namespace TradeJobbook.Api.Models.Properties;

/// <summary>
/// Request body for registering a property. The customer comes from the route.
/// Street address and city are required; rules are enforced by the Domain and violations return 400.
/// </summary>
public sealed record RegisterPropertyRequest(
    string? StreetAddress,
    string? Suburb,
    string? City,
    string? Postcode,
    string? AccessNotes)
{
    // Missing required values are passed as empty strings so the Domain reports them as required.
    public RegisterPropertyCommand ToCommand(Guid customerId) => new(
        customerId,
        StreetAddress ?? string.Empty,
        Suburb,
        City ?? string.Empty,
        Postcode,
        AccessNotes);
}
