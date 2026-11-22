using TradeJobbook.Application.Common;

namespace TradeJobbook.UnitTests.TestDoubles;

/// <summary>
/// Stores files in memory and records every save and delete. Can be told to fail a delete,
/// or to run an action after each save (for example, cancelling the request).
/// </summary>
public sealed class FakeFileStorage : IFileStorage
{
    /// <summary>Files currently "on disk", keyed by storage path.</summary>
    public Dictionary<string, byte[]> Files { get; } = new();
    public List<string> SavedPaths { get; } = new();
    public List<string> DeleteAttempts { get; } = new();
    public List<CancellationToken> DeleteTokens { get; } = new();

    /// <summary>When set, the delete attempt with this number (1-based) throws an IOException.</summary>
    public int? FailDeleteOnAttempt { get; set; }

    /// <summary>Runs after each successful save.</summary>
    public Action? AfterSave { get; set; }

    public async Task<string> SaveAsync(Stream content, string fileName, string contentType, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);

        var storagePath = $"test-storage/{Guid.NewGuid():N}";
        Files[storagePath] = buffer.ToArray();
        SavedPaths.Add(storagePath);

        AfterSave?.Invoke();
        return storagePath;
    }

    public Task DeleteAsync(string storagePath, CancellationToken ct)
    {
        DeleteAttempts.Add(storagePath);
        DeleteTokens.Add(ct);

        if (DeleteAttempts.Count == FailDeleteOnAttempt)
        {
            throw new IOException("Simulated delete failure.");
        }

        Files.Remove(storagePath);
        return Task.CompletedTask;
    }

    public Task<Stream?> OpenReadAsync(string storagePath, CancellationToken ct) =>
        Task.FromResult<Stream?>(Files.TryGetValue(storagePath, out var content) ? new MemoryStream(content, writable: false) : null);
}
