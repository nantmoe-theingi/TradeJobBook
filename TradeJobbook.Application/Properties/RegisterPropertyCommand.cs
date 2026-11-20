namespace TradeJobbook.Application.Properties;

/// <summary>
/// Input for registering a property for an existing customer. Validation rules are enforced by the Property entity.
/// </summary>
public sealed record RegisterPropertyCommand(
    Guid CustomerId,
    string StreetAddress,
    string? Suburb,
    string City,
    string? Postcode,
    string? AccessNotes);
