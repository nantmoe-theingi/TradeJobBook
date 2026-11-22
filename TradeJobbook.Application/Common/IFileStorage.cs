namespace TradeJobbook.Application.Common;

/// <summary>
/// Stores uploaded files outside the database. Only file details are saved in PostgreSQL.
/// </summary>
public interface IFileStorage
{
    /// <summary>Saves the file and returns its storage path.</summary>
    Task<string> SaveAsync(Stream content, string fileName, string contentType, CancellationToken ct);

    Task DeleteAsync(string storagePath, CancellationToken ct);

    /// <summary>Opens a stored file for reading, or returns null if it no longer exists. The caller disposes the stream.</summary>
    Task<Stream?> OpenReadAsync(string storagePath, CancellationToken ct);
}
