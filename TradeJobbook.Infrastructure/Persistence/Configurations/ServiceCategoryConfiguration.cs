using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradeJobbook.Domain.Trades;
using TradeJobbook.Infrastructure.Persistence.Seed;

namespace TradeJobbook.Infrastructure.Persistence.Configurations;

internal sealed class ServiceCategoryConfiguration : IEntityTypeConfiguration<ServiceCategory>
{
    public void Configure(EntityTypeBuilder<ServiceCategory> builder)
    {
        builder.ToTable("ServiceCategories");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.Name).IsRequired().HasMaxLength(ServiceCategory.NameMaxLength);
        builder.Property(c => c.IsActive).IsRequired();

        builder.HasOne<TradeType>()
            .WithMany()
            .HasForeignKey(c => c.TradeTypeId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        // Category names are unique within a trade type. This index also serves the foreign key.
        builder.HasIndex(c => new { c.TradeTypeId, c.Name }).IsUnique();

        // Anonymous objects let EF seed the private setters without changing the Domain entity.
        builder.HasData(ServiceCategorySeed.All.Select(c => new
        {
            c.Id,
            c.TradeTypeId,
            c.Name,
            IsActive = true
        }));
    }
}
