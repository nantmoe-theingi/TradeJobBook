using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.ServiceRequests;

/// <summary>
/// Details of a photo attached to a service request. The file itself is stored outside the database.
/// Created only through <see cref="ServiceRequest.AddAttachment"/>.
/// </summary>
public sealed class ServiceRequestAttachment
{
    public const int OriginalFileNameMaxLength = 255;
    public const int StoragePathMaxLength = 500;
    public const int ContentTypeMaxLength = 100;
    public const long MaxFileSizeBytes = 10 * 1024 * 1024;

    public static readonly IReadOnlySet<string> AllowedContentTypes =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "image/jpeg", "image/png", "image/heic" };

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
        var normalisedContentType = Guard.Required(contentType, ContentTypeMaxLength, "Content type").ToLowerInvariant();

        if (!AllowedContentTypes.Contains(normalisedContentType))
        {
            throw new DomainException("Only JPEG, PNG, and HEIC photos can be attached.");
        }

        if (fileSizeBytes <= 0)
        {
            throw new DomainException("Photo file is empty.");
        }

        if (fileSizeBytes > MaxFileSizeBytes)
        {
            throw new DomainException("Each photo must be 10 MB or smaller.");
        }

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
