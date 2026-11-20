using TradeJobbook.Domain.Customers;

namespace TradeJobbook.Application.Customers;

public sealed record CustomerResult(
    Guid Id,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? Phone,
    string? Email,
    string? Notes,
    DateTime CreatedAtUtc)
{
    internal static CustomerResult From(Customer customer) => new(
        customer.Id,
        customer.FirstName,
        customer.LastName,
        customer.CompanyName,
        customer.Phone,
        customer.Email,
        customer.Notes,
        customer.CreatedAtUtc);
}
