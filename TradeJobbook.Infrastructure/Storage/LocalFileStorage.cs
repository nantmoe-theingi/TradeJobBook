using System.Text.RegularExpressions;
using TradeJobbook.Application.Common;

namespace TradeJobbook.Infrastructure.Storage;

/// <summary>
/// Stores files on the local disk under a single root folder. Intended for development.
/// </summary>
/// <remarks>
/// Uploaded file names are never used in paths: each file gets a generated name, so user input
/// cannot choose or overwrite a location. Returned storage paths are relative to the root folder
/// and use forward slashes, e.g. "2026/11/3f2b...c9.jpg".
/// </remarks>
internal sealed class LocalFileStorage : IFileStorage
{
    private static readonly IReadOnlyDictionary<string, string> ExtensionsByContentType =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["image/jpeg"] = ".jpg",
            ["image/png"] = ".png",
            ["image/heic"] = ".heic"
        };

    private static readonly Regex SafeExtensionPattern = new(@"^\.[a-z0-9]{1,10}$", RegexOptions.Compiled);

    private readonly string _rootPath;

    /// <param name="rootPath">Absolute path of the storage folder.</param>
    public LocalFileStorage(string rootPath)
    {
        if (!Path.IsPathFullyQualified(rootPath))
        {
            throw new ArgumentException("Storage root path must be absolute.", nameof(rootPath));
        }

        // Trailing separator makes the "is inside the root" check exact (so "/storage-other" is not inside "/storage").
        _rootPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootPath)) + Path.DirectorySeparatorChar;
    }

    public async Task<string> SaveAsync(Stream content, string fileName, string contentType, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);

        var now = DateTime.UtcNow;
        var relativePath = $"{now:yyyy}/{now:MM}/{Guid.NewGuid():N}{GetExtension(fileName, contentType)}";
        var fullPath = ToFullPath(relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        // CreateNew guarantees an existing file is never overwritten.
        var fileStream = new FileStream(
            fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 81920, useAsync: true);

        try
        {
            await using (fileStream)
            {
                await content.CopyToAsync(fileStream, ct);
            }
        }
        catch
        {
            // Don't leave a partial file behind if the copy fails or is cancelled.
            File.Delete(fullPath);
            throw;
        }

        return relativePath;
    }

    public Task DeleteAsync(string storagePath, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var fullPath = ToFullPath(storagePath);

        // Deleting a file that is already gone is not an error, so cleanup can safely be retried.
        File.Delete(fullPath);

        return Task.CompletedTask;
    }

    public Task<Stream?> OpenReadAsync(string storagePath, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var fullPath = ToFullPath(storagePath);

        if (!File.Exists(fullPath))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(
            fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 81920, useAsync: true);

        return Task.FromResult<Stream?>(stream);
    }

    /// <summary>
    /// Converts a relative storage path to an absolute path, rejecting anything that resolves outside the root folder.
    /// </summary>
    private string ToFullPath(string storagePath)
    {
        if (string.IsNullOrWhiteSpace(storagePath) || Path.IsPathRooted(storagePath))
        {
            throw new ArgumentException("Storage path must be a non-empty relative path.", nameof(storagePath));
        }

        var fullPath = Path.GetFullPath(Path.Combine(_rootPath, storagePath));

        if (!fullPath.StartsWith(_rootPath, StringComparison.Ordinal))
        {
            throw new ArgumentException("Storage path must be inside the storage folder.", nameof(storagePath));
        }

        return fullPath;
    }

    /// <summary>
    /// Chooses the extension from the content type, falling back to a sanitised extension from the uploaded name.
    /// </summary>
    private static string GetExtension(string? fileName, string? contentType)
    {
        if (contentType is not null && ExtensionsByContentType.TryGetValue(contentType.Trim(), out var extension))
        {
            return extension;
        }

        var uploadedExtension = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();

        return SafeExtensionPattern.IsMatch(uploadedExtension) ? uploadedExtension : string.Empty;
    }
}
