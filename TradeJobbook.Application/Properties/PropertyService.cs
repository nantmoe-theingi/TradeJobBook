using TradeJobbook.Application.Common;
using TradeJobbook.Application.Customers;
using TradeJobbook.Domain.Customers;
using TradeJobbook.Domain.Properties;

namespace TradeJobbook.Application.Properties;

/// <summary>
/// Property use cases for Scenario 1: list a customer's properties or register a new one.
/// Business rules live in the Property entity; invalid input surfaces as a DomainException.
/// </summary>
public sealed class PropertyService
{
    private readonly ICustomerRepository _customerRepository;
    private readonly IPropertyRepository _propertyRepository;
    private readonly TimeProvider _timeProvider;

    public PropertyService(
        ICustomerRepository customerRepository,
        IPropertyRepository propertyRepository,
        TimeProvider timeProvider)
    {
        _customerRepository = customerRepository;
        _propertyRepository = propertyRepository;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<PropertyResult>> ListByCustomerAsync(Guid customerId, CancellationToken ct)
    {
        var properties = await _propertyRepository.ListByCustomerAsync(customerId, ct);

        return properties.Select(PropertyResult.From).ToList();
    }

    /// <exception cref="NotFoundException">The customer does not exist.</exception>
    public async Task<PropertyResult> RegisterAsync(RegisterPropertyCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        _ = await _customerRepository.GetByIdAsync(command.CustomerId, ct)
            ?? throw new NotFoundException(nameof(Customer), command.CustomerId);

        var property = Property.Create(
            command.CustomerId,
            command.StreetAddress,
            command.Suburb,
            command.City,
            command.Postcode,
            command.AccessNotes,
            _timeProvider.GetUtcNow().UtcDateTime);

        await _propertyRepository.AddAsync(property, ct);

        return PropertyResult.From(property);
    }
}
