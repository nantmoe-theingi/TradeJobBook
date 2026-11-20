using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradeJobbook.Domain.Customers;
using TradeJobbook.Domain.Properties;

namespace TradeJobbook.Infrastructure.Persistence.Configurations;

internal sealed class PropertyConfiguration : IEntityTypeConfiguration<Property>
{
    public void Configure(EntityTypeBuilder<Property> builder)
    {
        builder.ToTable("Properties");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.StreetAddress).IsRequired().HasMaxLength(Property.StreetAddressMaxLength);
        builder.Property(p => p.Suburb).HasMaxLength(Property.SuburbMaxLength);
        builder.Property(p => p.City).IsRequired().HasMaxLength(Property.CityMaxLength);
        builder.Property(p => p.Postcode).HasMaxLength(Property.PostcodeLength);
        builder.Property(p => p.AccessNotes).HasMaxLength(Property.AccessNotesMaxLength);
        builder.Property(p => p.CreatedAtUtc).IsRequired();

        // A customer with properties cannot be deleted until its properties are dealt with.
        builder.HasOne<Customer>()
            .WithMany()
            .HasForeignKey(p => p.CustomerId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
