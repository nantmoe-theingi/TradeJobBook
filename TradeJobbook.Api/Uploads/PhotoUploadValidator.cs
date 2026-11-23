using System.Text;
using TradeJobbook.Domain.ServiceRequests;

namespace TradeJobbook.Api.Uploads;

/// <summary>
/// Checks uploaded photos before any are stored. Limits come from the Domain constants so the numbers
/// are defined once; this adds a file-content check the Domain cannot do, because it never sees the bytes.
/// </summary>
internal static class PhotoUploadValidator
{
    private const int HeaderLength = 12;

    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] FtypBox = Encoding.ASCII.GetBytes("ftyp");

    // HEIF/HEIC major brands (ISO/IEC 23008-12). Stored at bytes 8–11, after the "ftyp" box type at bytes 4–7.
    private static readonly HashSet<string> HeicBrands = ["heic", "heix", "hevc", "hevx", "heim", "heis", "mif1", "msf1"];

    /// <summary>Checks a service request's photos: at most 10, each acceptable.</summary>
    /// <returns>An error message for the first rejected photo, or null if all photos are acceptable.</returns>
    public static async Task<string?> ValidateAsync(IReadOnlyList<IFormFile> photos, CancellationToken ct)
    {
        if (photos.Count > ServiceRequest.MaxAttachments)
        {
            return $"A service request can have at most {ServiceRequest.MaxAttachments} photos.";
        }

        return await ValidateFilesAsync(photos, ct);
    }

    /// <summary>
    /// Checks each photo's size, type and actual content (the same rules for request and job photos). The caller checks
    /// how many photos are allowed.
    /// </summary>
    /// <returns>An error message for the first rejected photo, or null if all photos are acceptable.</returns>
    public static async Task<string?> ValidateFilesAsync(IReadOnlyList<IFormFile> photos, CancellationToken ct)
    {
        foreach (var photo in photos)
        {
            var name = GetDisplayFileName(photo);
            var contentType = photo.ContentType?.Trim().ToLowerInvariant() ?? string.Empty;

            if (photo.Length > ServiceRequestAttachment.MaxFileSizeBytes)
            {
                return $"Photo '{name}' is larger than {ServiceRequestAttachment.MaxFileSizeBytes / (1024 * 1024)} MB.";
            }

            if (!ServiceRequestAttachment.AllowedContentTypes.Contains(contentType))
            {
                return $"Photo '{name}' has an unsupported type. Only JPEG, PNG, and HEIC photos are allowed.";
            }

            if (!await ContentMatchesTypeAsync(photo, contentType, ct))
            {
                return $"Photo '{name}' is not a valid {DisplayName(contentType)} file.";
            }
        }

        return null;
    }

    /// <summary>
    /// The uploaded file name without any client folder path. Some browsers send a full path such as
    /// "C:\Users\me\photo.jpg"; both separators are stripped so the result is the same on every server OS.
    /// </summary>
    public static string GetDisplayFileName(IFormFile photo)
    {
        var fileName = photo.FileName ?? string.Empty;

        return fileName[(fileName.LastIndexOfAny(['\\', '/']) + 1)..];
    }

    private static async Task<bool> ContentMatchesTypeAsync(IFormFile photo, string contentType, CancellationToken ct)
    {
        var header = new byte[HeaderLength];

        await using (var stream = photo.OpenReadStream())
        {
            var bytesRead = await stream.ReadAtLeastAsync(header, HeaderLength, throwOnEndOfStream: false, ct);
            header = header[..bytesRead];
        }

        return contentType switch
        {
            "image/jpeg" => header.AsSpan().StartsWith(JpegSignature),
            "image/png" => header.AsSpan().StartsWith(PngSignature),
            "image/heic" => header.Length >= HeaderLength
                && header.AsSpan(4, 4).SequenceEqual(FtypBox)
                && HeicBrands.Contains(Encoding.ASCII.GetString(header, 8, 4)),
            _ => false
        };
    }

    private static string DisplayName(string contentType) => contentType switch
    {
        "image/jpeg" => "JPEG",
        "image/png" => "PNG",
        "image/heic" => "HEIC",
        _ => contentType
    };
}
