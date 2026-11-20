using TradeJobbook.Domain.Properties;

namespace TradeJobbook.Application.Properties;

public interface IPropertyRepository
{
    Task<IReadOnlyList<Property>> ListByCustomerAsync(Guid customerId, CancellationToken ct);

    Task<Property?> GetByIdAsync(Guid id, CancellationToken ct);

    /// <summary>Adds and saves the property.</summary>
    Task AddAsync(Property property, CancellationToken ct);
}
