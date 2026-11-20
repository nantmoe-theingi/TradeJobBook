using TradeJobbook.Domain.Customers;

namespace TradeJobbook.Application.Customers;

/// <summary>
/// Customer use cases for Scenario 1: find an existing customer or register a new one.
/// Business rules live in the Customer entity; invalid input surfaces as a DomainException.
/// </summary>
public sealed class CustomerService
{
    public const int MaxSearchResults = 20;

    private readonly ICustomerRepository _customerRepository;
    private readonly TimeProvider _timeProvider;

    public CustomerService(ICustomerRepository customerRepository, TimeProvider timeProvider)
    {
        _customerRepository = customerRepository;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<CustomerResult>> SearchAsync(string searchTerm, CancellationToken ct)
    {
        var customers = await _customerRepository.SearchAsync(searchTerm, MaxSearchResults, ct);

        return customers.Select(CustomerResult.From).ToList();
    }

    public async Task<CustomerResult> RegisterAsync(RegisterCustomerCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var customer = Customer.Create(
            command.FirstName,
            command.LastName,
            command.CompanyName,
            command.Phone,
            command.Email,
            command.Notes,
            _timeProvider.GetUtcNow().UtcDateTime);

        await _customerRepository.AddAsync(customer, ct);

        return CustomerResult.From(customer);
    }
}
