using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TradeJobbook.IntegrationTests.Support;

/// <summary>
/// Hosts the real API in memory against a test database and storage folder.
/// Uses the Production environment so developer user secrets are never loaded.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly TestDatabase _database;

    public ApiFactory(TestDatabase database)
    {
        _database = database;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("ConnectionStrings:TradeJobbook", _database.ConnectionString);
        builder.UseSetting("FileStorage:LocalRootPath", _database.StoragePath);
    }
}
