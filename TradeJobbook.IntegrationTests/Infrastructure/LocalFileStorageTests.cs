using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.Application.Common;
using TradeJobbook.Infrastructure;

namespace TradeJobbook.IntegrationTests.Infrastructure;

/// <summary>Tests the real local file storage in a temporary folder. No database is needed.</summary>
public sealed class LocalFileStorageTests : IDisposable
{
    private readonly string _workFolder = Path.Combine(Path.GetTempPath(), "tradejobbook-tests", Guid.NewGuid().ToString("N"));
    private readonly string _storageRoot;
    private readonly IFileStorage _storage;

    public LocalFileStorageTests()
    {
        _storageRoot = Path.Combine(_workFolder, "store");
        Directory.CreateDirectory(Path.Combine(_workFolder, "store-other"));
        File.WriteAllText(Path.Combine(_workFolder, "store-other", "keep.txt"), "keep");
        File.WriteAllText(Path.Combine(_workFolder, "outside.txt"), "keep");

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:TradeJobbook"] = "Host=unused",
                ["FileStorage:LocalRootPath"] = _storageRoot
            })
            .Build();

        _storage = new ServiceCollection()
            .AddInfrastructure(configuration)
            .BuildServiceProvider()
            .GetRequiredService<IFileStorage>();
    }

    public void Dispose() => Directory.Delete(_workFolder, recursive: true);

    private static MemoryStream Content(string text = "image bytes") => new(Encoding.UTF8.GetBytes(text));

    [Fact]
    public async Task SaveAsync_UsesGeneratedRelativePath_NotTheUploadedName()
    {
        var storagePath = await _storage.SaveAsync(Content("hello"), "../../etc/passwd.jpg", "image/jpeg", default);

        Assert.Matches(new Regex(@"^\d{4}/\d{2}/[0-9a-f]{32}\.jpg$"), storagePath);
        Assert.DoesNotContain("passwd", storagePath);
        Assert.Equal("hello", await File.ReadAllTextAsync(Path.Combine(_storageRoot, storagePath)));
    }

    [Theory]
    [InlineData("image/png", ".png")]
    [InlineData("IMAGE/HEIC", ".heic")]
    public async Task SaveAsync_ChoosesExtensionFromContentType(string contentType, string expectedExtension)
    {
        var storagePath = await _storage.SaveAsync(Content(), "photo.jpeg", contentType, default);

        Assert.EndsWith(expectedExtension, storagePath);
    }

    [Fact]
    public async Task SaveAsync_SameUploadedNameTwice_CreatesTwoFiles()
    {
        var first = await _storage.SaveAsync(Content(), "photo.jpg", "image/jpeg", default);
        var second = await _storage.SaveAsync(Content(), "photo.jpg", "image/jpeg", default);

        Assert.NotEqual(first, second);
    }

    [Fact]
    public async Task DeleteAsync_RemovesFile_AndRepeatingIsHarmless()
    {
        var storagePath = await _storage.SaveAsync(Content(), "photo.jpg", "image/jpeg", default);

        await _storage.DeleteAsync(storagePath, default);
        await _storage.DeleteAsync(storagePath, default);

        Assert.False(File.Exists(Path.Combine(_storageRoot, storagePath)));
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("2026/../../outside.txt")]
    [InlineData("../store-other/keep.txt")]
    [InlineData("")]
    public async Task DeleteAsync_PathOutsideStorageFolder_IsRejected(string storagePath)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _storage.DeleteAsync(storagePath, default));

        Assert.True(File.Exists(Path.Combine(_workFolder, "outside.txt")));
        Assert.True(File.Exists(Path.Combine(_workFolder, "store-other", "keep.txt")));
    }

    [Fact]
    public async Task DeleteAsync_AbsolutePath_IsRejected()
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => _storage.DeleteAsync(Path.Combine(_workFolder, "outside.txt"), default));
    }
}
