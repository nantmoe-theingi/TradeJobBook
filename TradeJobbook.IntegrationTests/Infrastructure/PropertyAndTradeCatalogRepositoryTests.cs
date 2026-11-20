using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.Application.Customers;
using TradeJobbook.Application.Properties;
using TradeJobbook.Application.Trades;
using TradeJobbook.Domain.Customers;
using TradeJobbook.Domain.Properties;
using TradeJobbook.Domain.Trades;
using TradeJobbook.IntegrationTests.Support;
using TradeJobbook.Infrastructure.Persistence;
using TradeJobbook.Infrastructure.Persistence.Seed;

namespace TradeJobbook.IntegrationTests.Infrastructure;

[Collection(PostgresCollection.Name)]
public sealed class PropertyAndTradeCatalogRepositoryTests : IAsyncLifetime
{
    private readonly PostgresFixture _postgres;
    private TestDatabase _database = null!;

    public PropertyAndTradeCatalogRepositoryTests(PostgresFixture postgres) => _postgres = postgres;

    public async Task InitializeAsync() => _database = await TestDatabase.CreateAsync(_postgres);

    public async Task DisposeAsync() => await _database.DisposeAsync();

    private async Task<Customer> AddCustomerAsync(string firstName)
    {
        var customer = Customer.Create(firstName, "Test", null, "021", null, null, DateTime.UtcNow);
        await using var scope = _database.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ICustomerRepository>().AddAsync(customer, default);
        return customer;
    }

    [Fact]
    public async Task Properties_ListByCustomer_ReturnsOnlyThatCustomersPropertiesSortedByStreet()
    {
        var jane = await AddCustomerAsync("Jane");
        var bob = await AddCustomerAsync("Bob");

        await using (var scope = _database.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IPropertyRepository>();
            await repository.AddAsync(Property.Create(jane.Id, "22 Queen Street", null, "Auckland", "1010", null, DateTime.UtcNow), default);
            await repository.AddAsync(Property.Create(jane.Id, "1 Beach Road", null, "Auckland", null, null, DateTime.UtcNow), default);
            await repository.AddAsync(Property.Create(bob.Id, "5 Hill Avenue", null, "Auckland", null, null, DateTime.UtcNow), default);
        }

        await using (var scope = _database.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IPropertyRepository>();
            var properties = await repository.ListByCustomerAsync(jane.Id, default);

            Assert.Equal(new[] { "1 Beach Road", "22 Queen Street" }, properties.Select(p => p.StreetAddress));
            Assert.Equal("1010", (await repository.GetByIdAsync(properties[1].Id, default))?.Postcode);
            Assert.Empty(await repository.ListByCustomerAsync(Guid.NewGuid(), default));
        }
    }

    [Fact]
    public async Task Properties_ForUnknownCustomer_AreRejectedByForeignKey()
    {
        await using var scope = _database.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IPropertyRepository>();

        await Assert.ThrowsAsync<DbUpdateException>(() => repository.AddAsync(
            Property.Create(Guid.NewGuid(), "9 Nowhere Lane", null, "Auckland", null, null, DateTime.UtcNow), default));
    }

    [Fact]
    public async Task TradeCatalog_ListsOnlyActiveRecords_ButIdLookupsReturnInactiveOnes()
    {
        var gas = TradeType.Create("Gas");
        var gasLeak = ServiceCategory.Create(gas.Id, "Gas leak");
        gas.Deactivate();
        var retired = ServiceCategory.Create(TradeTypeSeed.PlumbingId, "Retired category");
        retired.Deactivate();

        await using (var scope = _database.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.AddRange(gas, gasLeak, retired);
            await db.SaveChangesAsync();
        }

        await using (var scope = _database.CreateScope())
        {
            var catalog = scope.ServiceProvider.GetRequiredService<ITradeCatalogRepository>();

            Assert.Equal(new[] { "Electrical", "Plumbing" }, (await catalog.ListActiveTradeTypesAsync(default)).Select(t => t.Name));

            var plumbingCategories = await catalog.ListActiveCategoriesAsync(TradeTypeSeed.PlumbingId, default);
            Assert.Equal(5, plumbingCategories.Count);
            Assert.DoesNotContain(plumbingCategories, c => c.Name == "Retired category");
            Assert.Equal(plumbingCategories.Select(c => c.Name).Order(), plumbingCategories.Select(c => c.Name));

            // Categories under an inactive trade type are hidden even though the category itself is active.
            Assert.Empty(await catalog.ListActiveCategoriesAsync(gas.Id, default));

            Assert.False((await catalog.GetTradeTypeByIdAsync(gas.Id, default))!.IsActive);
            Assert.False((await catalog.GetServiceCategoryByIdAsync(retired.Id, default))!.IsActive);
            Assert.Null(await catalog.GetServiceCategoryByIdAsync(Guid.NewGuid(), default));
        }
    }
}
