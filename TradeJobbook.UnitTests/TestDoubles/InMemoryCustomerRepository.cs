using TradeJobbook.Application.Customers;
using TradeJobbook.Domain.Customers;

namespace TradeJobbook.UnitTests.TestDoubles;

/// <summary>Keeps customers in a list and records how it was called.</summary>
public sealed class InMemoryCustomerRepository : ICustomerRepository
{
    public List<Customer> Customers { get; } = new();
    public string? LastSearchTerm { get; private set; }
    public int? LastMaxResults { get; private set; }

    public Task<IReadOnlyList<Customer>> SearchAsync(string searchTerm, int maxResults, CancellationToken ct)
    {
        LastSearchTerm = searchTerm;
        LastMaxResults = maxResults;

        // Matching rules live in the real repository; the stand-in just returns what it holds.
        IReadOnlyList<Customer> results = Customers.Take(maxResults).ToList();
        return Task.FromResult(results);
    }

    public Task<Customer?> GetByIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Customers.FirstOrDefault(c => c.Id == id));

    public Task AddAsync(Customer customer, CancellationToken ct)
    {
        Customers.Add(customer);
        return Task.CompletedTask;
    }
}
