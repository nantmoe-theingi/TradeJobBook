using TradeJobbook.Application.Customers;

namespace TradeJobbook.Api.Models.Customers;

public sealed record CustomerResponse(
    Guid Id,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? Phone,
    string? Email,
    string? Notes,
    DateTime CreatedAtUtc)
{
    public static CustomerResponse From(CustomerResult result) => new(
        result.Id,
        result.FirstName,
        result.LastName,
        result.CompanyName,
        result.Phone,
        result.Email,
        result.Notes,
        result.CreatedAtUtc);
}
