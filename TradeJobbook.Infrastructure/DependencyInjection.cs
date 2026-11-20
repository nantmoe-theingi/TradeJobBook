using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.Application.Common;
using TradeJobbook.Application.Customers;
using TradeJobbook.Application.Properties;
using TradeJobbook.Application.ServiceRequests;
using TradeJobbook.Application.Trades;
using TradeJobbook.Infrastructure.Persistence;
using TradeJobbook.Infrastructure.Persistence.Repositories;
using TradeJobbook.Infrastructure.ServiceRequests;
using TradeJobbook.Infrastructure.Storage;

namespace TradeJobbook.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "TradeJobbook";
    public const string LocalStorageRootPathKey = "FileStorage:LocalRootPath";

    // Set by the ASP.NET Core host; relative storage paths are resolved against it.
    private const string ContentRootKey = "contentRoot";

    /// <summary>
    /// Registers Infrastructure services. The connection string is read from configuration
    /// (user secrets or environment variables), never from source files.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string 'ConnectionStrings:{ConnectionStringName}' is not configured. " +
                "Set it with user secrets or the ConnectionStrings__TradeJobbook environment variable.");
        }

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IPropertyRepository, PropertyRepository>();
        services.AddScoped<ITradeCatalogRepository, TradeCatalogRepository>();
        services.AddScoped<IServiceRequestRepository, ServiceRequestRepository>();
        services.AddScoped<IServiceRequestNumberGenerator, ServiceRequestNumberGenerator>();

        // The storage path is checked when file storage is first used, not at startup, so tools such as
        // EF Core migrations still run in environments without a storage path configured.
        services.AddSingleton<IFileStorage>(_ => new LocalFileStorage(ResolveLocalStorageRoot(configuration)));

        return services;
    }

    private static string ResolveLocalStorageRoot(IConfiguration configuration)
    {
        var configuredPath = configuration[LocalStorageRootPathKey];

        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            throw new InvalidOperationException($"File storage path '{LocalStorageRootPathKey}' is not configured.");
        }

        var basePath = configuration[ContentRootKey] ?? Directory.GetCurrentDirectory();

        return Path.GetFullPath(configuredPath, basePath);
    }
}
