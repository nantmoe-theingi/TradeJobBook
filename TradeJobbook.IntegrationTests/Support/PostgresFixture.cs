using Npgsql;
using Testcontainers.PostgreSql;

namespace TradeJobbook.IntegrationTests.Support;

/// <summary>
/// Starts one temporary PostgreSQL 16 container for the whole test run and removes it afterwards.
/// It runs on a random port with its own credentials, so it can never touch the development database.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    // Same image as docker-compose.yml.
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:16").Build();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <summary>Connection string for a database with the given name inside the container.</summary>
    public string ConnectionStringFor(string databaseName) =>
        new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = databaseName }.ConnectionString;
}

/// <summary>Test classes marked [Collection(PostgresCollection.Name)] share the one container.</summary>
[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Postgres";
}
