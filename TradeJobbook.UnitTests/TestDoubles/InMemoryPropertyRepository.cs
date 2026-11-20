using TradeJobbook.Application.Properties;
using TradeJobbook.Domain.Properties;

namespace TradeJobbook.UnitTests.TestDoubles;

/// <summary>Keeps properties in a list.</summary>
public sealed class InMemoryPropertyRepository : IPropertyRepository
{
    public List<Property> Properties { get; } = new();

    public Task<IReadOnlyList<Property>> ListByCustomerAsync(Guid customerId, CancellationToken ct)
    {
        IReadOnlyList<Property> results = Properties.Where(p => p.CustomerId == customerId).ToList();
        return Task.FromResult(results);
    }

    public Task<Property?> GetByIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Properties.FirstOrDefault(p => p.Id == id));

    public Task AddAsync(Property property, CancellationToken ct)
    {
        Properties.Add(property);
        return Task.CompletedTask;
    }
}
