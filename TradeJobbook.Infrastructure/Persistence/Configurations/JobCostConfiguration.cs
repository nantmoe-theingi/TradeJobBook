using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.WorkOrders;
using TradeJobbook.Infrastructure.Identity;

namespace TradeJobbook.Infrastructure.Persistence.Configurations;

// Travel and other costs on a completed job (Scenario 4), named as in the blueprint's database requirements. Each
// belongs to a work order (configured in WorkOrderConfiguration).
internal sealed class JobCostConfiguration : IEntityTypeConfiguration<JobCost>
{
    private const int EnumMaxLength = 20;

    public void Configure(EntityTypeBuilder<JobCost> builder)
    {
        builder.ToTable("JobCosts", table =>
        {
            table.HasCheckConstraint(
                "CK_JobCosts_Amount",
                $"\"Amount\" >= 0 AND \"Amount\" <= {Money.MaxAmount.ToString(CultureInfo.InvariantCulture)}");
            table.HasCheckConstraint(
                "CK_JobCosts_ChangedBy",
                "(\"ChangedByUserId\" IS NULL) = (\"ChangedAtUtc\" IS NULL)");
        });

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.Type).IsRequired().HasConversion<string>().HasMaxLength(EnumMaxLength);
        builder.Property(c => c.Description).IsRequired().HasMaxLength(JobCost.DescriptionMaxLength);
        builder.Property(c => c.Amount).IsRequired().HasPrecision(12, 2);
        builder.Property(c => c.CreatedAtUtc).IsRequired();

        // A work order's costs are read in the order they were added. This index also serves the foreign key.
        builder.HasIndex(c => new { c.WorkOrderId, c.CreatedAtUtc });

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.CreatedByUserId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.ChangedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
