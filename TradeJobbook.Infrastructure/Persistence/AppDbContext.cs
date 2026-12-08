using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TradeJobbook.Domain.Audit;
using TradeJobbook.Domain.Customers;
using TradeJobbook.Domain.Properties;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.Technicians;
using TradeJobbook.Domain.Trades;
using TradeJobbook.Domain.WorkOrders;
using TradeJobbook.Infrastructure.Identity;

namespace TradeJobbook.Infrastructure.Persistence;

/// <summary>
/// The application's database: business data plus the ASP.NET Core Identity tables (users, roles, and
/// related records), all in the same PostgreSQL database.
/// </summary>
public sealed class AppDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public const string ServiceRequestNumberSequence = "service_request_number_sequence";
    public const string WorkOrderNumberSequence = "work_order_number_sequence";

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Property> Properties => Set<Property>();
    public DbSet<TradeType> TradeTypes => Set<TradeType>();
    public DbSet<ServiceCategory> ServiceCategories => Set<ServiceCategory>();
    public DbSet<ServiceRequest> ServiceRequests => Set<ServiceRequest>();
    public DbSet<ServiceRequestAttachment> ServiceRequestAttachments => Set<ServiceRequestAttachment>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<WorkOrderStatusChange> WorkOrderStatusHistory => Set<WorkOrderStatusChange>();
    public DbSet<LabourEntry> LabourEntries => Set<LabourEntry>();
    public DbSet<MaterialUsage> MaterialUsages => Set<MaterialUsage>();
    public DbSet<JobNote> JobNotes => Set<JobNote>();
    public DbSet<JobAttachment> JobAttachments => Set<JobAttachment>();
    public DbSet<JobCost> JobCosts => Set<JobCost>();
    public DbSet<Technician> Technicians => Set<Technician>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Identity's own table mappings must be applied first, so our configurations can build on them.
        base.OnModelCreating(modelBuilder);

        // Picks up every IEntityTypeConfiguration in the Configurations folder.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Source of unique service request reference numbers.
        modelBuilder.HasSequence<long>(ServiceRequestNumberSequence)
            .StartsAt(1)
            .IncrementsBy(1);

        // Source of unique work order reference numbers (WO-000001), separate from service requests.
        modelBuilder.HasSequence<long>(WorkOrderNumberSequence)
            .StartsAt(1)
            .IncrementsBy(1);

        // Standard PostgreSQL extension needed by the appointments exclusion constraint (see AppointmentConfiguration).
        modelBuilder.HasPostgresExtension("btree_gist");
    }
}
