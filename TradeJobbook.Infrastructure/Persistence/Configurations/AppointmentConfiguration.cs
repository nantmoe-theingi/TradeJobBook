using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.Technicians;
using TradeJobbook.Domain.WorkOrders;
using TradeJobbook.Infrastructure.Identity;

namespace TradeJobbook.Infrastructure.Persistence.Configurations;

internal sealed class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    /// <summary>
    /// Exclusion constraint that stops a technician having two overlapping scheduled appointments, even when two
    /// people book at the same moment. EF Core cannot describe exclusion constraints, so the
    /// AddWorkOrdersAndScheduling migration creates it with SQL (it needs the btree_gist extension).
    /// </summary>
    public const string NoTechnicianOverlapConstraint = "EX_Appointments_NoTechnicianOverlap";

    /// <summary>Allows only one scheduled appointment per work order.</summary>
    public const string OneScheduledPerWorkOrderIndex = "IX_Appointments_WorkOrderId_Scheduled";

    private const int EnumMaxLength = 20;

    public void Configure(EntityTypeBuilder<Appointment> builder)
    {
        builder.ToTable("Appointments", table =>
            table.HasCheckConstraint("CK_Appointments_EndAfterStart", "\"EndUtc\" > \"StartUtc\""));

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.StartUtc).IsRequired();
        builder.Property(a => a.EndUtc).IsRequired();
        builder.Property(a => a.Status).IsRequired().HasConversion<string>().HasMaxLength(EnumMaxLength);
        builder.Property(a => a.CreatedAtUtc).IsRequired();
        builder.Property(a => a.CancellationReason).HasMaxLength(Appointment.CancellationReasonMaxLength);

        builder.HasIndex(a => a.WorkOrderId)
            .IsUnique()
            .HasFilter($"\"Status\" = '{nameof(AppointmentStatus.Scheduled)}'")
            .HasDatabaseName(OneScheduledPerWorkOrderIndex);

        // The weekly calendar and availability checks read a technician's appointments by date.
        builder.HasIndex(a => new { a.TechnicianId, a.StartUtc });

        builder.HasOne<WorkOrder>()
            .WithMany()
            .HasForeignKey(a => a.WorkOrderId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Technician>()
            .WithMany()
            .HasForeignKey(a => a.TechnicianId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(a => a.CreatedByUserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(a => a.CancelledByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
