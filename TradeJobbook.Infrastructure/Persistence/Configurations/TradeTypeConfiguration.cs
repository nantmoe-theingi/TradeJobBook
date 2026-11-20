using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradeJobbook.Domain.Trades;
using TradeJobbook.Infrastructure.Persistence.Seed;

namespace TradeJobbook.Infrastructure.Persistence.Configurations;

internal sealed class TradeTypeConfiguration : IEntityTypeConfiguration<TradeType>
{
    public void Configure(EntityTypeBuilder<TradeType> builder)
    {
        builder.ToTable("TradeTypes");

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        builder.Property(t => t.Name).IsRequired().HasMaxLength(TradeType.NameMaxLength);
        builder.Property(t => t.IsActive).IsRequired();

        builder.HasIndex(t => t.Name).IsUnique();

        // Anonymous objects let EF seed the private setters without changing the Domain entity.
        builder.HasData(
            new { Id = TradeTypeSeed.PlumbingId, Name = TradeTypeSeed.PlumbingName, IsActive = true },
            new { Id = TradeTypeSeed.ElectricalId, Name = TradeTypeSeed.ElectricalName, IsActive = true });
    }
}
