using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradeJobbook.Domain.Customers;
using TradeJobbook.Domain.Properties;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.Trades;
using TradeJobbook.Infrastructure.Identity;

namespace TradeJobbook.Infrastructure.Persistence.Configurations;

internal sealed class ServiceRequestConfiguration : IEntityTypeConfiguration<ServiceRequest>
{
    private const int EnumMaxLength = 20;

    public void Configure(EntityTypeBuilder<ServiceRequest> builder)
    {
        builder.ToTable("ServiceRequests");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.ReferenceNumber).IsRequired().HasMaxLength(ServiceRequest.ReferenceNumberMaxLength);
        builder.HasIndex(r => r.ReferenceNumber).IsUnique();

        builder.Property(r => r.Title).IsRequired().HasMaxLength(ServiceRequest.TitleMaxLength);
        builder.Property(r => r.Description).IsRequired().HasMaxLength(ServiceRequest.DescriptionMaxLength);

        // Enums are stored as text so the database is readable and adding values later is safe.
        builder.Property(r => r.Priority).IsRequired().HasConversion<string>().HasMaxLength(EnumMaxLength);
        builder.Property(r => r.Source).IsRequired().HasConversion<string>().HasMaxLength(EnumMaxLength);
        builder.Property(r => r.Status).IsRequired().HasConversion<string>().HasMaxLength(EnumMaxLength);

        builder.Property(r => r.PreferredServiceDate);
        builder.Property(r => r.CreatedAtUtc).IsRequired();

        // The request inbox lists requests by status.
        builder.HasIndex(r => r.Status);

        // Who reviewed and converted the request, and when (set as the request moves New → Reviewed → Converted).
        builder.Property(r => r.ReviewNote).HasMaxLength(ServiceRequest.ReviewNoteMaxLength);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(r => r.ReviewedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(r => r.ConvertedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Related records cannot be deleted while service requests refer to them.
        builder.HasOne<Customer>()
            .WithMany()
            .HasForeignKey(r => r.CustomerId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Property>()
            .WithMany()
            .HasForeignKey(r => r.PropertyId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<TradeType>()
            .WithMany()
            .HasForeignKey(r => r.TradeTypeId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ServiceCategory>()
            .WithMany()
            .HasForeignKey(r => r.ServiceCategoryId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        // Attachments are reached through the read-only Attachments property, backed by the _attachments field.
        builder.HasMany(r => r.Attachments)
            .WithOne()
            .HasForeignKey(a => a.ServiceRequestId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(r => r.Attachments)
            .HasField("_attachments")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
