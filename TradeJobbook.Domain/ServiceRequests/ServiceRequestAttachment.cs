using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.ServiceRequests;

/// <summary>
/// Details of a photo attached to a service request. The file itself is stored outside the database.
/// Created only through <see cref="ServiceRequest.AddAttachment"/>.
/// </summary>
public sealed class ServiceRequestAttachment
{
    public const int OriginalFileNameMaxLength = PhotoFile.OriginalFileNameMaxLength;
    public const int StoragePathMaxLength = PhotoFile.StoragePathMaxLength;
    public const int ContentTypeMaxLength = PhotoFile.ContentTypeMaxLength;
    public const long MaxFileSizeBytes = PhotoFile.MaxFileSizeBytes;

    public static readonly IReadOnlySet<string> AllowedContentTypes = PhotoFile.AllowedContentTypes;

    public Guid Id { get; private set; }
    public Guid ServiceRequestId { get; private set; }
    public string OriginalFileName { get; private set; } = null!;
    public string StoragePath { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public long FileSizeBytes { get; private set; }
    public DateTime UploadedAtUtc { get; private set; }

    // Required by Entity Framework Core when loading from the database.
    private ServiceRequestAttachment()
    {
    }

    internal static ServiceRequestAttachment Create(
        Guid serviceRequestId,
        string originalFileName,
        string storagePath,
        string contentType,
        long fileSizeBytes,
        DateTime utcNow)
    {
        var normalisedContentType = PhotoFile.Validate(contentType, fileSizeBytes);

        return new ServiceRequestAttachment
        {
            Id = Guid.NewGuid(),
            ServiceRequestId = Guard.NotEmpty(serviceRequestId, "Service request"),
            OriginalFileName = Guard.Required(originalFileName, OriginalFileNameMaxLength, "File name"),
            StoragePath = Guard.Required(storagePath, StoragePathMaxLength, "Storage path"),
            ContentType = normalisedContentType,
            FileSizeBytes = fileSizeBytes,
            UploadedAtUtc = Guard.Utc(utcNow, "Upload date")
        };
    }
}
