using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradeJobbook.Domain.Audit;
using TradeJobbook.Infrastructure.Identity;

namespace TradeJobbook.Infrastructure.Persistence.Configurations;

internal sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    private const int EnumMaxLength = 50;

    public void Configure(EntityTypeBuilder<AuditEvent> builder)
    {
        builder.ToTable("AuditEvents");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.TargetType).IsRequired().HasConversion<string>().HasMaxLength(EnumMaxLength);
        builder.Property(e => e.TargetId).IsRequired();
        builder.Property(e => e.Action).IsRequired().HasConversion<string>().HasMaxLength(EnumMaxLength);
        builder.Property(e => e.OccurredAtUtc).IsRequired();

        // jsonb makes PostgreSQL reject anything that isn't valid JSON.
        builder.Property(e => e.Details).HasColumnType("jsonb");

        // TargetId has no foreign key: it can point to a user, a technician or a work order.
        // Audit history is read per target, newest first.
        builder.HasIndex(e => new { e.TargetType, e.TargetId, e.OccurredAtUtc });

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(e => e.ActorUserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
