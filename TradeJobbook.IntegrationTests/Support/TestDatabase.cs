using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TradeJobbook.Infrastructure;
using TradeJobbook.Infrastructure.Persistence;

namespace TradeJobbook.IntegrationTests.Support;

/// <summary>
/// A freshly migrated database (and empty storage folder) for one test, with Infrastructure
/// registered exactly as the API registers it.
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private TestDatabase(string databaseName, string connectionString, string storagePath, ServiceProvider services)
    {
        DatabaseName = databaseName;
        ConnectionString = connectionString;
        StoragePath = storagePath;
        Services = services;
    }

    public string DatabaseName { get; }
    public string ConnectionString { get; }
    public string StoragePath { get; }
    public ServiceProvider Services { get; }

    public static async Task<TestDatabase> CreateAsync(PostgresFixture postgres)
    {
        var databaseName = $"test_{Guid.NewGuid():N}";
        var connectionString = postgres.ConnectionStringFor(databaseName);
        var storagePath = Path.Combine(Path.GetTempPath(), "tradejobbook-tests", Guid.NewGuid().ToString("N"));

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:TradeJobbook"] = connectionString,
                ["FileStorage:LocalRootPath"] = storagePath
            })
            .Build();

        var services = new ServiceCollection()
            .AddSingleton(TimeProvider.System)
            .AddLogging()
            .AddInfrastructure(configuration)
            .BuildServiceProvider();

        // MigrateAsync creates the database and applies every migration, including the seed data.
        await using (var scope = services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        }

        return new TestDatabase(databaseName, connectionString, storagePath, services);
    }

    /// <summary>A new scope gets a new AppDbContext, like a new HTTP request would.</summary>
    public AsyncServiceScope CreateScope() => Services.CreateAsyncScope();

    public int StoredFileCount() =>
        Directory.Exists(StoragePath) ? Directory.GetFiles(StoragePath, "*", SearchOption.AllDirectories).Length : 0;

    public async ValueTask DisposeAsync()
    {
        await Services.DisposeAsync();

        // Close this database's pooled connections now, rather than leaving them idle. Otherwise connections
        // from earlier tests add up across the run and exceed PostgreSQL's connection limit.
        NpgsqlConnection.ClearPool(new NpgsqlConnection(ConnectionString));

        if (Directory.Exists(StoragePath))
        {
            Directory.Delete(StoragePath, recursive: true);
        }
    }
}
