using TradeJobbook.Application.Customers;

namespace TradeJobbook.Api.Models.Customers;

/// <summary>
/// Request body for registering a customer. Provide a first and last name, a company name, or both,
/// and at least one of phone or email. Rules are enforced by the Domain; violations return 400.
/// </summary>
public sealed record RegisterCustomerRequest(
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? Phone,
    string? Email,
    string? Notes)
{
    public RegisterCustomerCommand ToCommand() =>
        new(FirstName, LastName, CompanyName, Phone, Email, Notes);
}
