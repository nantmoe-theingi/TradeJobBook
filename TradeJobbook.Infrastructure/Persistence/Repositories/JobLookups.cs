using Microsoft.EntityFrameworkCore;
using TradeJobbook.Application.Common;

namespace TradeJobbook.Infrastructure.Persistence.Repositories;

/// <summary>Reads the customer, property, trade and user names shown with service requests and work orders.</summary>
internal static class JobLookups
{
    public sealed record JobContext(
        CustomerSummary Customer, PropertySummary Property, NamedReference TradeType, NamedReference ServiceCategory);

    public static async Task<JobContext> LoadAsync(
        AppDbContext dbContext, Guid customerId, Guid propertyId, Guid tradeTypeId, Guid serviceCategoryId, CancellationToken ct)
    {
        var customer = await dbContext.Customers.AsNoTracking().SingleAsync(c => c.Id == customerId, ct);
        var property = await dbContext.Properties.AsNoTracking().SingleAsync(p => p.Id == propertyId, ct);
        var tradeType = await dbContext.TradeTypes.AsNoTracking().SingleAsync(t => t.Id == tradeTypeId, ct);
        var category = await dbContext.ServiceCategories.AsNoTracking().SingleAsync(c => c.Id == serviceCategoryId, ct);

        return new JobContext(
            new CustomerSummary(
                customer.Id, DisplayFormat.CustomerName(customer.FirstName, customer.LastName, customer.CompanyName),
                customer.Phone, customer.Email),
            new PropertySummary(
                property.Id, DisplayFormat.Address(property.StreetAddress, property.Suburb, property.City, property.Postcode),
                property.AccessNotes),
            new NamedReference(tradeType.Id, tradeType.Name),
            new NamedReference(category.Id, category.Name));
    }

    /// <summary>Display names of the given users, keyed by user ID. Null IDs are ignored.</summary>
    public static async Task<Dictionary<Guid, string>> UserNamesAsync(
        AppDbContext dbContext, IEnumerable<Guid?> userIds, CancellationToken ct)
    {
        var ids = userIds.OfType<Guid>().Distinct().ToList();

        return ids.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Users.AsNoTracking()
                .Where(u => ids.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);
    }
}
