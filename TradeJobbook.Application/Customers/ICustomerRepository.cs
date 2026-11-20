using TradeJobbook.Domain.Customers;

namespace TradeJobbook.Application.Customers;

public interface ICustomerRepository
{
    /// <summary>
    /// Finds customers whose name, company name, phone, or email matches the search term (case-insensitive).
    /// </summary>
    Task<IReadOnlyList<Customer>> SearchAsync(string searchTerm, int maxResults, CancellationToken ct);

    Task<Customer?> GetByIdAsync(Guid id, CancellationToken ct);

    /// <summary>Adds and saves the customer.</summary>
    Task AddAsync(Customer customer, CancellationToken ct);
}
