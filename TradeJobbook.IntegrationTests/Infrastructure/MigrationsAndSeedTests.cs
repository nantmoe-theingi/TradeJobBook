using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.IntegrationTests.Support;
using TradeJobbook.Infrastructure.Persistence;
using TradeJobbook.Infrastructure.Persistence.Seed;

namespace TradeJobbook.IntegrationTests.Infrastructure;

[Collection(PostgresCollection.Name)]
public sealed class MigrationsAndSeedTests : IAsyncLifetime
{
    private readonly PostgresFixture _postgres;
    private TestDatabase _database = null!;

    public MigrationsAndSeedTests(PostgresFixture postgres) => _postgres = postgres;

    public async Task InitializeAsync() => _database = await TestDatabase.CreateAsync(_postgres);

    public async Task DisposeAsync() => await _database.DisposeAsync();

    [Fact]
    public async Task AllMigrations_ApplyToEmptyDatabase_WithNoPendingModelChanges()
    {
        await using var scope = _database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var applied = await db.Database.GetAppliedMigrationsAsync();
        var pending = await db.Database.GetPendingMigrationsAsync();

        Assert.Equal(db.Database.GetMigrations(), applied);
        Assert.Empty(pending);
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task SeedData_ContainsTradeTypesWithFixedIds()
    {
        await using var scope = _database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var tradeTypes = await db.TradeTypes.AsNoTracking().OrderBy(t => t.Name).ToListAsync();

        Assert.Equal(
            new[] { (TradeTypeSeed.ElectricalId, "Electrical", true), (TradeTypeSeed.PlumbingId, "Plumbing", true) },
            tradeTypes.Select(t => (t.Id, t.Name, t.IsActive)));
    }

    [Fact]
    public async Task SeedData_ContainsActiveCategoriesWithFixedIds()
    {
        await using var scope = _database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var categories = await db.ServiceCategories.AsNoTracking().ToListAsync();

        Assert.Equal(10, categories.Count);
        Assert.All(categories, c => Assert.True(c.IsActive));
        Assert.Equal(
            ServiceCategorySeed.All.Select(c => (c.Id, c.TradeTypeId, c.Name)).OrderBy(c => c.Id),
            categories.Select(c => (c.Id, c.TradeTypeId, c.Name)).OrderBy(c => c.Id));
    }

    [Fact]
    public async Task SeedData_ContainsTheThreeRolesWithFixedIds()
    {
        await using var scope = _database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var roles = await db.Roles.AsNoTracking().OrderBy(r => r.Name).ToListAsync();

        Assert.Equal(
            RoleSeed.All.Select(r => (r.Id, r.Name, r.Name.ToUpperInvariant())).OrderBy(r => r.Name),
            roles.Select(r => (r.Id, r.Name!, r.NormalizedName!)));
        Assert.Empty(await db.Users.ToListAsync());
    }

    [Theory]
    [InlineData(AppDbContext.ServiceRequestNumberSequence)]
    [InlineData(AppDbContext.WorkOrderNumberSequence)]
    public async Task NumberSequence_Exists(string sequenceName)
    {
        await using var scope = _database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var count = await db.Database
            .SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM pg_sequences WHERE sequencename = {0}",
                sequenceName)
            .SingleAsync();

        Assert.Equal(1, count);
    }

    [Fact]
    public async Task TheTestDatabaseServer_AllowsEnoughConnections_ForTheConcurrencyTests()
    {
        await using var scope = _database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var maxConnections = await db.Database
            .SqlQueryRaw<int>("SELECT setting::int AS \"Value\" FROM pg_settings WHERE name = 'max_connections'")
            .SingleAsync();

        Assert.Equal(PostgresFixture.MaxConnections, maxConnections);
    }

    [Fact]
    public async Task AppointmentOverlapConstraint_AndItsExtension_Exist()
    {
        await using var scope = _database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var extensions = await db.Database
            .SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM pg_extension WHERE extname = 'btree_gist'")
            .SingleAsync();
        var constraintType = await db.Database
            .SqlQueryRaw<string>(
                "SELECT contype::text AS \"Value\" FROM pg_constraint WHERE conname = 'EX_Appointments_NoTechnicianOverlap'")
            .SingleAsync();

        Assert.Equal(1, extensions);
        Assert.Equal("x", constraintType); // x = exclusion constraint
    }
}
