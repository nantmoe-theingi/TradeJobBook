using Microsoft.EntityFrameworkCore;
using TradeJobbook.Domain.Customers;
using TradeJobbook.Domain.Properties;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.Trades;

namespace TradeJobbook.Infrastructure.Persistence;

public sealed class AppDbContext : DbContext
{
    public const string ServiceRequestNumberSequence = "service_request_number_sequence";

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Property> Properties => Set<Property>();
    public DbSet<TradeType> TradeTypes => Set<TradeType>();
    public DbSet<ServiceCategory> ServiceCategories => Set<ServiceCategory>();
    public DbSet<ServiceRequest> ServiceRequests => Set<ServiceRequest>();
    public DbSet<ServiceRequestAttachment> ServiceRequestAttachments => Set<ServiceRequestAttachment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Picks up every IEntityTypeConfiguration in the Configurations folder.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Source of unique service request reference numbers.
        modelBuilder.HasSequence<long>(ServiceRequestNumberSequence)
            .StartsAt(1)
            .IncrementsBy(1);
    }
}
