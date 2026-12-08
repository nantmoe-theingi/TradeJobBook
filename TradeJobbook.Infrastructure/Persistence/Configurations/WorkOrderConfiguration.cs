using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Customers;
using TradeJobbook.Domain.Properties;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.Trades;
using TradeJobbook.Domain.WorkOrders;
using TradeJobbook.Infrastructure.Identity;

namespace TradeJobbook.Infrastructure.Persistence.Configurations;

internal sealed class WorkOrderConfiguration : IEntityTypeConfiguration<WorkOrder>
{
    /// <summary>
    /// Shadow property mapped to PostgreSQL's xmin system column, which changes on every update. EF Core checks it
    /// when saving, so two people editing or scheduling the same work order cannot overwrite each other's changes.
    /// </summary>
    public const string RowVersion = "RowVersion";

    private const int EnumMaxLength = 20;

    public void Configure(EntityTypeBuilder<WorkOrder> builder)
    {
        builder.ToTable("WorkOrders", table =>
        {
            table.HasCheckConstraint(
                "CK_WorkOrders_EstimatedDuration",
                $"\"EstimatedDurationMinutes\" BETWEEN {SchedulingRules.MinDurationMinutes} AND {SchedulingRules.MaxDurationMinutes}" +
                $" AND \"EstimatedDurationMinutes\" % {SchedulingRules.SlotMinutes} = 0");

            table.HasCheckConstraint("CK_WorkOrders_CompletedVisitCount", "\"CompletedVisitCount\" >= 0");

            // A completed work order always has its summary and who completed it, and only a completed one does.
            table.HasCheckConstraint(
                "CK_WorkOrders_Completion",
                $"(\"Status\" = '{nameof(WorkOrderStatus.Completed)}') = " +
                "(\"CompletedAtUtc\" IS NOT NULL AND \"CompletedByUserId\" IS NOT NULL AND \"CompletionSummary\" IS NOT NULL)");

            // A customer charge is within range, only on a completed work order, and always has who set it and when.
            table.HasCheckConstraint(
                "CK_WorkOrders_CustomerCharge",
                "\"CustomerCharge\" IS NULL OR " +
                $"(\"CustomerCharge\" >= 0 AND \"CustomerCharge\" <= {Money.MaxAmount.ToString(CultureInfo.InvariantCulture)}" +
                $" AND \"Status\" = '{nameof(WorkOrderStatus.Completed)}')");
            table.HasCheckConstraint(
                "CK_WorkOrders_CustomerChargeSetBy",
                "(\"CustomerCharge\" IS NULL) = (\"CustomerChargeSetByUserId\" IS NULL AND \"CustomerChargeSetAtUtc\" IS NULL)");
        });

        builder.HasKey(w => w.Id);
        builder.Property(w => w.Id).ValueGeneratedNever();

        builder.Property(w => w.ReferenceNumber).IsRequired().HasMaxLength(WorkOrder.ReferenceNumberMaxLength);
        builder.HasIndex(w => w.ReferenceNumber).IsUnique();

        builder.Property(w => w.Title).IsRequired().HasMaxLength(WorkOrder.TitleMaxLength);
        builder.Property(w => w.Description).IsRequired().HasMaxLength(WorkOrder.DescriptionMaxLength);
        builder.Property(w => w.Priority).IsRequired().HasConversion<string>().HasMaxLength(EnumMaxLength);
        builder.Property(w => w.Status).IsRequired().HasConversion<string>().HasMaxLength(EnumMaxLength);
        builder.Property(w => w.EstimatedDurationMinutes).IsRequired();
        builder.Property(w => w.CreatedAtUtc).IsRequired();
        builder.Property(w => w.CompletionSummary).HasMaxLength(WorkOrder.CompletionSummaryMaxLength);
        builder.Property(w => w.CompletedVisitCount).IsRequired();
        builder.Property(w => w.CustomerCharge).HasPrecision(12, 2);

        builder.Property<uint>(RowVersion).IsRowVersion();

        builder.HasIndex(w => w.Status);

        // One work order per service request.
        builder.HasOne<ServiceRequest>()
            .WithOne()
            .HasForeignKey<WorkOrder>(w => w.ServiceRequestId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Customer>()
            .WithMany()
            .HasForeignKey(w => w.CustomerId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Property>()
            .WithMany()
            .HasForeignKey(w => w.PropertyId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<TradeType>()
            .WithMany()
            .HasForeignKey(w => w.TradeTypeId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ServiceCategory>()
            .WithMany()
            .HasForeignKey(w => w.ServiceCategoryId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(w => w.CreatedByUserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(w => w.StartedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(w => w.CompletedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(w => w.CustomerChargeSetByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Work records belong to the work order: removing one from its collection deletes the row. Work orders
        // themselves are never deleted, so nothing is lost after completion.
        builder.HasMany(w => w.LabourEntries).WithOne().HasForeignKey(e => e.WorkOrderId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(w => w.MaterialUsages).WithOne().HasForeignKey(m => m.WorkOrderId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(w => w.Notes).WithOne().HasForeignKey(n => n.WorkOrderId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(w => w.Attachments).WithOne().HasForeignKey(a => a.WorkOrderId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(w => w.Costs).WithOne().HasForeignKey(c => c.WorkOrderId).IsRequired().OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(w => w.LabourEntries).HasField("_labourEntries").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(w => w.MaterialUsages).HasField("_materialUsages").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(w => w.Notes).HasField("_notes").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(w => w.Attachments).HasField("_attachments").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(w => w.Costs).HasField("_costs").UsePropertyAccessMode(PropertyAccessMode.Field);

        // Status history is reached through the read-only StatusHistory property, backed by the _statusHistory field.
        builder.HasMany(w => w.StatusHistory)
            .WithOne()
            .HasForeignKey(c => c.WorkOrderId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(w => w.StatusHistory)
            .HasField("_statusHistory")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class WorkOrderStatusChangeConfiguration : IEntityTypeConfiguration<WorkOrderStatusChange>
{
    private const int EnumMaxLength = 20;

    public void Configure(EntityTypeBuilder<WorkOrderStatusChange> builder)
    {
        builder.ToTable("WorkOrderStatusHistory");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.FromStatus).HasConversion<string>().HasMaxLength(EnumMaxLength);
        builder.Property(c => c.ToStatus).IsRequired().HasConversion<string>().HasMaxLength(EnumMaxLength);
        builder.Property(c => c.ChangedAtUtc).IsRequired();
        builder.Property(c => c.Note).HasMaxLength(WorkOrderStatusChange.NoteMaxLength);

        // A work order's history is read in time order. This index also serves the foreign key.
        builder.HasIndex(c => new { c.WorkOrderId, c.ChangedAtUtc });

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(c => c.ChangedByUserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
