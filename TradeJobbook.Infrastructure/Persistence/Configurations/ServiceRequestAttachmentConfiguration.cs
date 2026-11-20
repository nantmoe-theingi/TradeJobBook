using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradeJobbook.Domain.ServiceRequests;

namespace TradeJobbook.Infrastructure.Persistence.Configurations;

internal sealed class ServiceRequestAttachmentConfiguration : IEntityTypeConfiguration<ServiceRequestAttachment>
{
    public void Configure(EntityTypeBuilder<ServiceRequestAttachment> builder)
    {
        builder.ToTable("ServiceRequestAttachments");

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.OriginalFileName).IsRequired().HasMaxLength(ServiceRequestAttachment.OriginalFileNameMaxLength);
        builder.Property(a => a.StoragePath).IsRequired().HasMaxLength(ServiceRequestAttachment.StoragePathMaxLength);
        builder.Property(a => a.ContentType).IsRequired().HasMaxLength(ServiceRequestAttachment.ContentTypeMaxLength);
        builder.Property(a => a.FileSizeBytes).IsRequired();
        builder.Property(a => a.UploadedAtUtc).IsRequired();

        // The relationship to ServiceRequest is configured in ServiceRequestConfiguration.
    }
}
