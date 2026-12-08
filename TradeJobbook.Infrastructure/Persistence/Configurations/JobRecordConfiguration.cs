using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.Technicians;
using TradeJobbook.Domain.WorkOrders;
using TradeJobbook.Infrastructure.Identity;

namespace TradeJobbook.Infrastructure.Persistence.Configurations;

// The work records of Scenario 3, named as in the blueprint's database requirements. Each belongs to a work order
// (configured in WorkOrderConfiguration) and remembers the visit (appointment) and the user that recorded it.

internal sealed class LabourEntryConfiguration : IEntityTypeConfiguration<LabourEntry>
{
    public void Configure(EntityTypeBuilder<LabourEntry> builder)
    {
        builder.ToTable("LabourEntries", table =>
        {
            table.HasCheckConstraint("CK_LabourEntries_EndAfterStart", "\"EndUtc\" > \"StartUtc\"");
            table.HasCheckConstraint("CK_LabourEntries_MaxDuration", "\"EndUtc\" - \"StartUtc\" <= interval '12 hours'");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.StartUtc).IsRequired();
        builder.Property(e => e.EndUtc).IsRequired();
        builder.Property(e => e.Note).HasMaxLength(LabourEntry.NoteMaxLength);
        builder.Property(e => e.CreatedAtUtc).IsRequired();

        builder.HasIndex(e => new { e.WorkOrderId, e.StartUtc });
        // Labour by technician and date, for labour costs (Scenario 4).
        builder.HasIndex(e => new { e.TechnicianId, e.StartUtc });

        builder.HasOne<Appointment>().WithMany().HasForeignKey(e => e.AppointmentId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Technician>().WithMany().HasForeignKey(e => e.TechnicianId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(e => e.CreatedByUserId).IsRequired().OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MaterialUsageConfiguration : IEntityTypeConfiguration<MaterialUsage>
{
    public void Configure(EntityTypeBuilder<MaterialUsage> builder)
    {
        builder.ToTable("MaterialUsages", table =>
        {
            table.HasCheckConstraint("CK_MaterialUsages_QuantityPositive", "\"Quantity\" > 0");

            // The unit cost (Scenario 4) is within range and always has who set it and when.
            table.HasCheckConstraint(
                "CK_MaterialUsages_UnitCost",
                $"\"UnitCost\" IS NULL OR (\"UnitCost\" >= 0 AND \"UnitCost\" <= {Money.MaxAmount.ToString(CultureInfo.InvariantCulture)})");
            table.HasCheckConstraint(
                "CK_MaterialUsages_UnitCostSetBy",
                "(\"UnitCost\" IS NULL) = (\"UnitCostSetByUserId\" IS NULL AND \"UnitCostSetAtUtc\" IS NULL)");
        });

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Description).IsRequired().HasMaxLength(MaterialUsage.DescriptionMaxLength);
        // Up to 99,999,999.99: two decimal places, matching the domain rule.
        builder.Property(m => m.Quantity).IsRequired().HasPrecision(10, 2);
        builder.Property(m => m.Unit).IsRequired().HasMaxLength(MaterialUsage.UnitMaxLength);
        builder.Property(m => m.CreatedAtUtc).IsRequired();
        builder.Property(m => m.UnitCost).HasPrecision(12, 2);

        builder.HasIndex(m => m.WorkOrderId);

        builder.HasOne<Appointment>().WithMany().HasForeignKey(m => m.AppointmentId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(m => m.CreatedByUserId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(m => m.UnitCostSetByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class JobNoteConfiguration : IEntityTypeConfiguration<JobNote>
{
    public void Configure(EntityTypeBuilder<JobNote> builder)
    {
        builder.ToTable("JobNotes");

        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.Text).IsRequired().HasMaxLength(JobNote.TextMaxLength);
        builder.Property(n => n.CreatedAtUtc).IsRequired();

        builder.HasIndex(n => new { n.WorkOrderId, n.CreatedAtUtc });

        builder.HasOne<Appointment>().WithMany().HasForeignKey(n => n.AppointmentId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(n => n.CreatedByUserId).IsRequired().OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class JobAttachmentConfiguration : IEntityTypeConfiguration<JobAttachment>
{
    public void Configure(EntityTypeBuilder<JobAttachment> builder)
    {
        builder.ToTable("JobAttachments", table =>
            table.HasCheckConstraint("CK_JobAttachments_FileSize", $"\"FileSizeBytes\" > 0 AND \"FileSizeBytes\" <= {JobAttachment.MaxFileSizeBytes}"));

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.OriginalFileName).IsRequired().HasMaxLength(JobAttachment.OriginalFileNameMaxLength);
        builder.Property(a => a.StoragePath).IsRequired().HasMaxLength(JobAttachment.StoragePathMaxLength);
        builder.Property(a => a.ContentType).IsRequired().HasMaxLength(JobAttachment.ContentTypeMaxLength);
        builder.Property(a => a.FileSizeBytes).IsRequired();
        builder.Property(a => a.Caption).HasMaxLength(JobAttachment.CaptionMaxLength);
        builder.Property(a => a.CreatedAtUtc).IsRequired();

        builder.HasIndex(a => new { a.WorkOrderId, a.CreatedAtUtc });

        builder.HasOne<Appointment>().WithMany().HasForeignKey(a => a.AppointmentId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.CreatedByUserId).IsRequired().OnDelete(DeleteBehavior.Restrict);
    }
}
