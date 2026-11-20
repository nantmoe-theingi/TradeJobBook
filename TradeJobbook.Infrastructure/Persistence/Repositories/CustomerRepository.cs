using Microsoft.EntityFrameworkCore;
using TradeJobbook.Application.Customers;
using TradeJobbook.Domain.Customers;

namespace TradeJobbook.Infrastructure.Persistence.Repositories;

internal sealed class CustomerRepository : ICustomerRepository
{
    private const string LikeEscapeCharacter = "\\";

    private readonly AppDbContext _dbContext;

    public CustomerRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<Customer>> SearchAsync(string searchTerm, int maxResults, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxResults);

        var trimmedTerm = searchTerm?.Trim();

        if (string.IsNullOrEmpty(trimmedTerm))
        {
            return Array.Empty<Customer>();
        }

        // Escape LIKE wildcards so characters such as % and _ in the search term are matched literally.
        var pattern = $"%{EscapeLikePattern(trimmedTerm)}%";

        return await _dbContext.Customers
            .AsNoTracking()
            .Where(c =>
                EF.Functions.ILike(c.FirstName!, pattern, LikeEscapeCharacter) ||
                EF.Functions.ILike(c.LastName!, pattern, LikeEscapeCharacter) ||
                EF.Functions.ILike(c.CompanyName!, pattern, LikeEscapeCharacter) ||
                EF.Functions.ILike(c.Phone!, pattern, LikeEscapeCharacter) ||
                EF.Functions.ILike(c.Email!, pattern, LikeEscapeCharacter))
            .OrderBy(c => c.LastName)
            .ThenBy(c => c.FirstName)
            .ThenBy(c => c.CompanyName)
            .ThenBy(c => c.Id)
            .Take(maxResults)
            .ToListAsync(ct);
    }

    public Task<Customer?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        return _dbContext.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, ct);
    }

    public async Task AddAsync(Customer customer, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(customer);

        _dbContext.Customers.Add(customer);
        await _dbContext.SaveChangesAsync(ct);
    }

    private static string EscapeLikePattern(string value)
    {
        return value
            .Replace(LikeEscapeCharacter, LikeEscapeCharacter + LikeEscapeCharacter)
            .Replace("%", LikeEscapeCharacter + "%")
            .Replace("_", LikeEscapeCharacter + "_");
    }
}
