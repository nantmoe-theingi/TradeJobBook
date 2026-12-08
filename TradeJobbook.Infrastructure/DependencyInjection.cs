using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.Application.Accounts;
using TradeJobbook.Application.Audit;
using TradeJobbook.Application.Common;
using TradeJobbook.Application.Costing;
using TradeJobbook.Application.Customers;
using TradeJobbook.Application.Properties;
using TradeJobbook.Application.Scheduling;
using TradeJobbook.Application.ServiceRequests;
using TradeJobbook.Application.Technicians;
using TradeJobbook.Application.WorkOrders;
using TradeJobbook.Application.Trades;
using TradeJobbook.Infrastructure.Identity;
using TradeJobbook.Infrastructure.Persistence;
using TradeJobbook.Infrastructure.Persistence.Repositories;
using TradeJobbook.Infrastructure.ServiceRequests;
using TradeJobbook.Infrastructure.Storage;
using TradeJobbook.Infrastructure.WorkOrders;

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
        services.AddScoped<ITechnicianRepository, TechnicianRepository>();
        services.AddScoped<IAuditLog, AuditLog>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserAccounts, UserAccounts>();
        services.AddScoped<IWorkOrderRepository, WorkOrderRepository>();
        services.AddScoped<IWorkOrderNumberGenerator, WorkOrderNumberGenerator>();
        services.AddScoped<IAppointmentRepository, AppointmentRepository>();
        services.AddScoped<ICostingRepository, CostingRepository>();

        // The storage path is checked when file storage is first used, not at startup, so tools such as
        // EF Core migrations still run in environments without a storage path configured.
        services.AddSingleton<IFileStorage>(_ => new LocalFileStorage(ResolveLocalStorageRoot(configuration)));

        AddIdentityStores(services);

        return services;
    }

    /// <summary>
    /// Registers ASP.NET Core Identity's user and role storage with the password and lockout rules.
    /// Signing in (cookies) is set up by the API, so this project has no web dependencies.
    /// </summary>
    private static void AddIdentityStores(IServiceCollection services)
    {
        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;

                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;

                // After 5 wrong passwords in a row, the account is locked for 15 minutes.
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

                // Staff accounts are created by the owner; there is no email confirmation step yet.
                options.SignIn.RequireConfirmedAccount = false;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>();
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
