using Microsoft.EntityFrameworkCore;
using TradeJobbook.Application.Properties;
using TradeJobbook.Domain.Properties;

namespace TradeJobbook.Infrastructure.Persistence.Repositories;

internal sealed class PropertyRepository : IPropertyRepository
{
    private readonly AppDbContext _dbContext;

    public PropertyRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<Property>> ListByCustomerAsync(Guid customerId, CancellationToken ct)
    {
        return await _dbContext.Properties
            .AsNoTracking()
            .Where(p => p.CustomerId == customerId)
            .OrderBy(p => p.StreetAddress)
            .ThenBy(p => p.Suburb)
            .ThenBy(p => p.Id)
            .ToListAsync(ct);
    }

    public Task<Property?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        return _dbContext.Properties
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    public async Task AddAsync(Property property, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(property);

        _dbContext.Properties.Add(property);
        await _dbContext.SaveChangesAsync(ct);
    }
}
