using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.Application.Customers;
using TradeJobbook.Domain.Customers;
using TradeJobbook.IntegrationTests.Support;

namespace TradeJobbook.IntegrationTests.Infrastructure;

[Collection(PostgresCollection.Name)]
public sealed class CustomerRepositoryTests : IAsyncLifetime
{
    private readonly PostgresFixture _postgres;
    private TestDatabase _database = null!;

    public CustomerRepositoryTests(PostgresFixture postgres) => _postgres = postgres;

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync(_postgres);

        var now = DateTime.UtcNow;
        await using var scope = _database.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<ICustomerRepository>();
        await repository.AddAsync(Customer.Create("Jane", "Smith", null, "021 555 1234", "jane@example.co.nz", null, now), default);
        await repository.AddAsync(Customer.Create(null, null, "ACME Plumbing_Supplies", null, "accounts@acme.nz", null, now), default);
        await repository.AddAsync(Customer.Create("Bob", "Brown", "Smithfield 100% Ltd", "09 444 0000", null, null, now), default);
    }

    public async Task DisposeAsync() => await _database.DisposeAsync();

    private async Task<IReadOnlyList<string?>> SearchNamesAsync(string term, int maxResults = 10)
    {
        await using var scope = _database.CreateScope();
        var results = await scope.ServiceProvider.GetRequiredService<ICustomerRepository>().SearchAsync(term, maxResults, default);
        return results.Select(c => c.FirstName ?? c.CompanyName).ToList();
    }

    [Theory]
    [InlineData("JANE", "Jane")]                          // first name, any case
    [InlineData("brown", "Bob")]                          // last name
    [InlineData("acme", "ACME Plumbing_Supplies")]        // company name
    [InlineData("555 12", "Jane")]                        // phone
    [InlineData("ACCOUNTS@", "ACME Plumbing_Supplies")]   // email
    public async Task SearchAsync_MatchesEachFieldIgnoringCase(string term, string expected)
    {
        Assert.Equal(new[] { expected }, await SearchNamesAsync(term));
    }

    [Fact]
    public async Task SearchAsync_SortsByLastNameThenFirstName()
    {
        // "smith" matches Jane Smith (last name) and Bob Brown (company "Smithfield").
        Assert.Equal(new[] { "Bob", "Jane" }, await SearchNamesAsync("smith"));
    }

    [Theory]
    [InlineData("100%", "Bob")]
    [InlineData("g_s", "ACME Plumbing_Supplies")]
    public async Task SearchAsync_TreatsWildcardCharactersLiterally(string term, string expected)
    {
        Assert.Equal(new[] { expected }, await SearchNamesAsync(term));
    }

    [Fact]
    public async Task SearchAsync_UnderscoreIsNotAWildcard()
    {
        Assert.Empty(await SearchNamesAsync("Plumbing_X"));
    }

    [Fact]
    public async Task SearchAsync_RespectsMaxResults()
    {
        Assert.Single(await SearchNamesAsync("smith", maxResults: 1));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SearchAsync_BlankTerm_ReturnsNothing(string term)
    {
        Assert.Empty(await SearchNamesAsync(term));
    }

    [Fact]
    public async Task AddAsync_ThenGetByIdInNewScope_ReturnsSavedCustomer()
    {
        var customer = Customer.Create("Aroha", "Ngata", null, null, "aroha@example.co.nz", "Prefers email", DateTime.UtcNow);

        await using (var scope = _database.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ICustomerRepository>().AddAsync(customer, default);
        }

        await using (var scope = _database.CreateScope())
        {
            var loaded = await scope.ServiceProvider.GetRequiredService<ICustomerRepository>().GetByIdAsync(customer.Id, default);

            Assert.NotNull(loaded);
            Assert.Equal("aroha@example.co.nz", loaded.Email);
            Assert.Equal("Prefers email", loaded.Notes);
            Assert.Equal(DateTimeKind.Utc, loaded.CreatedAtUtc.Kind);
            Assert.Null(await scope.ServiceProvider.GetRequiredService<ICustomerRepository>().GetByIdAsync(Guid.NewGuid(), default));
        }
    }
}
