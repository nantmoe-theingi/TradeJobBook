namespace TradeJobbook.Application.Customers;

/// <summary>
/// Input for registering a new customer. Validation rules are enforced by the Customer entity.
/// </summary>
public sealed record RegisterCustomerCommand(
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? Phone,
    string? Email,
    string? Notes);
