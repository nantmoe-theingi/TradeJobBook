using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.WorkOrders;

/// <summary>
/// Details of a photo taken on a job. The file itself is stored outside the database. There are no photo type labels;
/// the optional caption can say "Before" or "After". Recorded through <see cref="WorkOrder.AddAttachment"/>; only the
/// person who added it may change its caption or delete it.
/// </summary>
public sealed class JobAttachment
{
    public const int OriginalFileNameMaxLength = PhotoFile.OriginalFileNameMaxLength;
    public const int StoragePathMaxLength = PhotoFile.StoragePathMaxLength;
    public const int ContentTypeMaxLength = PhotoFile.ContentTypeMaxLength;
    public const long MaxFileSizeBytes = PhotoFile.MaxFileSizeBytes;
    public const int CaptionMaxLength = 200;

    public Guid Id { get; private set; }
    public Guid WorkOrderId { get; private set; }

    /// <summary>The visit during which this was added.</summary>
    public Guid AppointmentId { get; private set; }

    public string OriginalFileName { get; private set; } = null!;
    public string StoragePath { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public long FileSizeBytes { get; private set; }
    public string? Caption { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    // Required by Entity Framework Core when loading from the database.
    private JobAttachment()
    {
    }

    internal static JobAttachment Create(
        Guid workOrderId, Guid appointmentId, string originalFileName, string storagePath, string contentType,
        long fileSizeBytes, string? caption, Guid createdByUserId, DateTime utcNow)
    {
        var normalisedContentType = PhotoFile.Validate(contentType, fileSizeBytes);

        return new JobAttachment
        {
            Id = Guid.NewGuid(),
            WorkOrderId = Guard.NotEmpty(workOrderId, "Work order"),
            AppointmentId = Guard.NotEmpty(appointmentId, "Appointment"),
            OriginalFileName = Guard.Required(originalFileName, OriginalFileNameMaxLength, "File name"),
            StoragePath = Guard.Required(storagePath, StoragePathMaxLength, "Storage path"),
            ContentType = normalisedContentType,
            FileSizeBytes = fileSizeBytes,
            Caption = Guard.Optional(caption, CaptionMaxLength, "Caption"),
            CreatedByUserId = Guard.NotEmpty(createdByUserId, "Added by"),
            CreatedAtUtc = Guard.Utc(utcNow, nameof(utcNow))
        };
    }

    /// <summary>Returns true if the caption changed.</summary>
    internal bool ChangeCaption(string? caption)
    {
        var newCaption = Guard.Optional(caption, CaptionMaxLength, "Caption");

        if (newCaption == Caption)
        {
            return false;
        }

        Caption = newCaption;
        return true;
    }
}
