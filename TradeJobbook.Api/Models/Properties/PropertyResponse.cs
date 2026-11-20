using TradeJobbook.Application.Properties;

namespace TradeJobbook.Api.Models.Properties;

public sealed record PropertyResponse(
    Guid Id,
    Guid CustomerId,
    string StreetAddress,
    string? Suburb,
    string City,
    string? Postcode,
    string? AccessNotes,
    DateTime CreatedAtUtc)
{
    public static PropertyResponse From(PropertyResult result) => new(
        result.Id,
        result.CustomerId,
        result.StreetAddress,
        result.Suburb,
        result.City,
        result.Postcode,
        result.AccessNotes,
        result.CreatedAtUtc);
}
