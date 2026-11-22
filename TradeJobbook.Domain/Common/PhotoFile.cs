namespace TradeJobbook.Domain.Common;

/// <summary>
/// The photo rules shared by service request photos and job photos: JPEG, PNG or HEIC, up to 10 MB.
/// </summary>
internal static class PhotoFile
{
    public const int OriginalFileNameMaxLength = 255;
    public const int StoragePathMaxLength = 500;
    public const int ContentTypeMaxLength = 100;
    public const long MaxFileSizeBytes = 10 * 1024 * 1024;

    public static readonly IReadOnlySet<string> AllowedContentTypes =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "image/jpeg", "image/png", "image/heic" };

    /// <summary>Checks the type and size; returns the content type in lower case.</summary>
    public static string Validate(string contentType, long fileSizeBytes)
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

        return normalisedContentType;
    }
}
