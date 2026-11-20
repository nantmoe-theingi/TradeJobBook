using TradeJobbook.Domain.Properties;

namespace TradeJobbook.Application.Properties;

public sealed record PropertyResult(
    Guid Id,
    Guid CustomerId,
    string StreetAddress,
    string? Suburb,
    string City,
    string? Postcode,
    string? AccessNotes,
    DateTime CreatedAtUtc)
{
    internal static PropertyResult From(Property property) => new(
        property.Id,
        property.CustomerId,
        property.StreetAddress,
        property.Suburb,
        property.City,
        property.Postcode,
        property.AccessNotes,
        property.CreatedAtUtc);
}
