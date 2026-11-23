using Npgsql;
using Testcontainers.PostgreSql;

namespace TradeJobbook.IntegrationTests.Support;

/// <summary>
/// Starts one temporary PostgreSQL 16 container for the whole test run and removes it afterwards.
/// It runs on a random port with its own credentials, so it can never touch the development database.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    /// <summary>
    /// PostgreSQL's default is 100. Some tests open many connections at once (the number generator test opens 100), while
    /// connections from the previous test may still be closing, so the test server gets headroom. Test container only.
    /// </summary>
    public const int MaxConnections = 300;

    // Same image as docker-compose.yml.
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:16")
        .WithCommand("-c", $"max_connections={MaxConnections}")
        .Build();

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
