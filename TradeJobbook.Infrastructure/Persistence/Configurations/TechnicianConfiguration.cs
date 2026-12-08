using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Technicians;
using TradeJobbook.Domain.Trades;
using TradeJobbook.Infrastructure.Identity;

namespace TradeJobbook.Infrastructure.Persistence.Configurations;

internal sealed class TechnicianConfiguration : IEntityTypeConfiguration<Technician>
{
    public void Configure(EntityTypeBuilder<Technician> builder)
    {
        builder.ToTable("Technicians");

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        builder.Property(t => t.Phone).HasMaxLength(Technician.PhoneMaxLength);
        builder.Property(t => t.IsActive).IsRequired();
        builder.Property(t => t.CreatedAtUtc).IsRequired();

        // Each sign-in account has at most one technician profile.
        builder.HasOne<ApplicationUser>()
            .WithOne()
            .HasForeignKey<Technician>(t => t.UserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        // Skills, working hours and time off belong to the profile: removing one from its collection deletes the row.
        builder.HasMany(t => t.Skills).WithOne().HasForeignKey(s => s.TechnicianId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(t => t.WorkingHours).WithOne().HasForeignKey(h => h.TechnicianId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(t => t.TimeOff).WithOne().HasForeignKey(o => o.TechnicianId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(t => t.CostRates).WithOne().HasForeignKey(r => r.TechnicianId).IsRequired().OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(t => t.Skills).HasField("_skills").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(t => t.WorkingHours).HasField("_workingHours").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(t => t.TimeOff).HasField("_timeOff").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(t => t.CostRates).HasField("_costRates").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class TechnicianCostRateConfiguration : IEntityTypeConfiguration<TechnicianCostRate>
{
    public void Configure(EntityTypeBuilder<TechnicianCostRate> builder)
    {
        builder.ToTable("TechnicianCostRates", table =>
            table.HasCheckConstraint(
                "CK_TechnicianCostRates_HourlyRate",
                $"\"HourlyRate\" >= 0 AND \"HourlyRate\" <= {Money.MaxHourlyRate.ToString(CultureInfo.InvariantCulture)}"));

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.HourlyRate).IsRequired().HasPrecision(12, 2);
        builder.Property(r => r.EffectiveFrom).IsRequired();
        builder.Property(r => r.CreatedAtUtc).IsRequired();

        // One rate per technician per date. This index also serves the foreign key and finding the rate for a date.
        builder.HasIndex(r => new { r.TechnicianId, r.EffectiveFrom }).IsUnique();

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.CreatedByUserId).IsRequired().OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TechnicianSkillConfiguration : IEntityTypeConfiguration<TechnicianSkill>
{
    public void Configure(EntityTypeBuilder<TechnicianSkill> builder)
    {
        builder.ToTable("TechnicianSkills");

        // The composite key stops the same category being added twice.
        builder.HasKey(s => new { s.TechnicianId, s.ServiceCategoryId });

        builder.HasOne<ServiceCategory>()
            .WithMany()
            .HasForeignKey(s => s.ServiceCategoryId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TechnicianWorkingHoursConfiguration : IEntityTypeConfiguration<TechnicianWorkingHours>
{
    private const int DayOfWeekMaxLength = 10;

    public void Configure(EntityTypeBuilder<TechnicianWorkingHours> builder)
    {
        builder.ToTable("TechnicianWorkingHours", table =>
            table.HasCheckConstraint("CK_TechnicianWorkingHours_StartBeforeEnd", "\"StartTime\" < \"EndTime\""));

        // The composite key allows at most one block of hours per technician per weekday.
        builder.HasKey(h => new { h.TechnicianId, h.DayOfWeek });

        builder.Property(h => h.DayOfWeek).HasConversion<string>().HasMaxLength(DayOfWeekMaxLength);
        builder.Property(h => h.StartTime).IsRequired();
        builder.Property(h => h.EndTime).IsRequired();
    }
}

internal sealed class TechnicianTimeOffConfiguration : IEntityTypeConfiguration<TechnicianTimeOff>
{
    public void Configure(EntityTypeBuilder<TechnicianTimeOff> builder)
    {
        builder.ToTable("TechnicianTimeOff", table =>
            table.HasCheckConstraint("CK_TechnicianTimeOff_EndAfterStart", "\"EndUtc\" > \"StartUtc\""));

        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();

        builder.Property(o => o.StartUtc).IsRequired();
        builder.Property(o => o.EndUtc).IsRequired();
        builder.Property(o => o.Reason).IsRequired().HasMaxLength(TechnicianTimeOff.ReasonMaxLength);

        // Availability checks look up a technician's time off by date. This index also serves the foreign key.
        builder.HasIndex(o => new { o.TechnicianId, o.StartUtc });
    }
}
