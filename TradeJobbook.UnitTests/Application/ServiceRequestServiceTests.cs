using Microsoft.Extensions.Logging;
using TradeJobbook.Application.Common;
using TradeJobbook.Application.ServiceRequests;
using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Customers;
using TradeJobbook.Domain.Properties;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.Trades;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Application;

public class ServiceRequestServiceTests
{
    private readonly InMemoryCustomerRepository _customers = new();
    private readonly InMemoryPropertyRepository _properties = new();
    private readonly InMemoryTradeCatalogRepository _catalog = new();
    private readonly InMemoryServiceRequestRepository _requests = new();
    private readonly FakeServiceRequestNumberGenerator _numbers = new();
    private readonly FakeFileStorage _files = new();
    private readonly CapturingLogger<ServiceRequestService> _logger = new();

    private readonly Customer _customer;
    private readonly Property _property;
    private readonly TradeType _tradeType;
    private readonly ServiceCategory _category;
    private readonly ServiceRequestService _service;

    public ServiceRequestServiceTests()
    {
        _customer = TestData.NewCustomer();
        _property = TestData.NewProperty(_customer);
        _tradeType = TestData.NewTradeType();
        _category = TestData.NewCategory(_tradeType);

        _customers.Customers.Add(_customer);
        _properties.Properties.Add(_property);
        _catalog.TradeTypes.Add(_tradeType);
        _catalog.Categories.Add(_category);

        _service = new ServiceRequestService(
            _customers, _properties, _catalog, _requests, _numbers, _files,
            new FixedTimeProvider(TestData.UtcNow), _logger);
    }

    private CreateServiceRequestCommand Command(params AttachmentInput[] photos) => new(
        _customer.Id, _property.Id, _tradeType.Id, _category.Id,
        "Blocked sink", "Kitchen sink is blocked",
        ServiceRequestPriority.Urgent, ServiceRequestSource.Email,
        TestData.NzToday.AddDays(3), photos);

    private static AttachmentInput Photo(string fileName = "photo.jpg", string contentType = "image/jpeg", byte[]? content = null)
    {
        content ??= new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3 };
        return new AttachmentInput(fileName, contentType, content.Length, new MemoryStream(content));
    }

    [Fact]
    public async Task CreateAsync_ValidRequestWithPhotos_SavesFilesAndRequest()
    {
        var sinkBytes = new byte[] { 0xFF, 0xD8, 0xFF, 10, 20, 30 };

        var result = await _service.CreateAsync(
            Command(Photo("sink.jpg", content: sinkBytes), Photo("drain.png", "image/png")), CancellationToken.None);

        // Reference number and request details
        Assert.Equal("SR-000001", result.ReferenceNumber);
        Assert.Equal(1, _numbers.CallCount);
        Assert.Equal(ServiceRequestStatus.New, result.Status);
        Assert.Equal(ServiceRequestPriority.Urgent, result.Priority);
        Assert.Equal(ServiceRequestSource.Email, result.Source);
        Assert.Equal(TestData.NzToday.AddDays(3), result.PreferredServiceDate);
        Assert.Equal(TestData.UtcNow, result.CreatedAtUtc);

        // Both files stored with their content, and nothing deleted
        Assert.Equal(2, _files.Files.Count);
        Assert.Equal(sinkBytes, _files.Files[_files.SavedPaths[0]]);
        Assert.Empty(_files.DeleteAttempts);

        // Saved once; attachments hold only file details pointing at the stored files
        Assert.Equal(1, _requests.AddCallCount);
        var saved = Assert.Single(_requests.Saved);
        Assert.Equal(_files.SavedPaths, saved.Attachments.Select(a => a.StoragePath));
        Assert.Equal(new[] { "sink.jpg", "drain.png" }, result.Attachments.Select(a => a.OriginalFileName));
        Assert.Equal(sinkBytes.Length, result.Attachments[0].FileSizeBytes);
    }

    [Fact]
    public async Task CreateAsync_WithoutPhotos_SavesRequest()
    {
        var result = await _service.CreateAsync(Command(), CancellationToken.None);

        Assert.Empty(result.Attachments);
        Assert.Single(_requests.Saved);
        Assert.Empty(_files.SavedPaths);
    }

    [Fact]
    public void Result_DoesNotExposeStoragePath()
    {
        Assert.Null(typeof(ServiceRequestAttachmentResult).GetProperty("StoragePath"));
    }

    [Theory]
    [InlineData("Customer")]
    [InlineData("Property")]
    [InlineData("TradeType")]
    [InlineData("ServiceCategory")]
    public async Task CreateAsync_MissingRecord_ThrowsNotFoundBeforeAnythingElse(string missing)
    {
        var unknownId = Guid.NewGuid();
        var command = missing switch
        {
            "Customer" => Command(Photo()) with { CustomerId = unknownId },
            "Property" => Command(Photo()) with { PropertyId = unknownId },
            "TradeType" => Command(Photo()) with { TradeTypeId = unknownId },
            _ => Command(Photo()) with { ServiceCategoryId = unknownId }
        };

        var exception = await Assert.ThrowsAsync<NotFoundException>(() => _service.CreateAsync(command, CancellationToken.None));

        Assert.Equal(missing, exception.EntityName);
        Assert.Equal(unknownId, exception.Id);
        Assert.Equal(0, _numbers.CallCount);
        Assert.Empty(_files.SavedPaths);
        Assert.Equal(0, _requests.AddCallCount);
    }

    [Fact]
    public async Task CreateAsync_InvalidRequest_IsRejectedBeforeAnyFileIsSaved()
    {
        _category.Deactivate();

        await Assert.ThrowsAsync<DomainException>(() => _service.CreateAsync(Command(Photo()), CancellationToken.None));

        Assert.Empty(_files.SavedPaths);
        Assert.Equal(0, _requests.AddCallCount);
        // The reference number is taken before validation, so a rejected request leaves a gap in the numbering.
        Assert.Equal(1, _numbers.CallCount);
    }

    [Fact]
    public async Task CreateAsync_InvalidSecondPhoto_DeletesSavedFilesAndSavesNothing()
    {
        await Assert.ThrowsAsync<DomainException>(() => _service.CreateAsync(
            Command(Photo("ok.jpg"), Photo("document.pdf", "application/pdf")), CancellationToken.None));

        Assert.Equal(2, _files.SavedPaths.Count);
        Assert.Equal(_files.SavedPaths, _files.DeleteAttempts);
        Assert.Empty(_files.Files);
        Assert.Equal(0, _requests.AddCallCount);
    }

    [Fact]
    public async Task CreateAsync_ElevenPhotos_DeletesAllSavedFiles()
    {
        var photos = Enumerable.Range(1, 11).Select(i => Photo($"photo{i}.jpg")).ToArray();

        var exception = await Assert.ThrowsAsync<DomainException>(
            () => _service.CreateAsync(Command(photos), CancellationToken.None));

        Assert.Contains("at most 10 photos", exception.Message);
        Assert.Equal(11, _files.DeleteAttempts.Count);
        Assert.Empty(_files.Files);
        Assert.Equal(0, _requests.AddCallCount);
    }

    [Fact]
    public async Task CreateAsync_RepositoryFails_DeletesFilesAndRethrowsOriginalError()
    {
        var databaseError = new InvalidOperationException("database down");
        _requests.FailWith = databaseError;

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.CreateAsync(Command(Photo("a.jpg"), Photo("b.jpg")), CancellationToken.None));

        Assert.Same(databaseError, thrown);
        Assert.Equal(_files.SavedPaths, _files.DeleteAttempts);
        Assert.Empty(_files.Files);
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task CreateAsync_CleanupDeleteFails_TriesRemainingFilesLogsPathAndRethrowsOriginalError()
    {
        var databaseError = new InvalidOperationException("database down");
        _requests.FailWith = databaseError;
        _files.FailDeleteOnAttempt = 2;

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.CreateAsync(Command(Photo("1.jpg"), Photo("2.jpg"), Photo("3.jpg")), CancellationToken.None));

        Assert.Same(databaseError, thrown);

        // All three deletes attempted; only the failed one is left behind
        Assert.Equal(_files.SavedPaths, _files.DeleteAttempts);
        var leftBehind = Assert.Single(_files.Files).Key;
        Assert.Equal(_files.SavedPaths[1], leftBehind);

        // One warning naming the file that could not be deleted
        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(leftBehind, entry.Values["StoragePath"]);
        Assert.IsType<IOException>(entry.Exception);
    }

    [Fact]
    public async Task CreateAsync_CancelledAfterFirstFileSaved_StillCleansUp()
    {
        using var cancellation = new CancellationTokenSource();
        _files.AfterSave = cancellation.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _service.CreateAsync(Command(Photo("a.jpg"), Photo("b.jpg")), cancellation.Token));

        // The first file was saved, then deleted using a token that cannot be cancelled
        Assert.Single(_files.SavedPaths);
        Assert.Equal(_files.SavedPaths, _files.DeleteAttempts);
        Assert.All(_files.DeleteTokens, token => Assert.False(token.CanBeCanceled));
        Assert.Empty(_files.Files);
        Assert.Equal(0, _requests.AddCallCount);
    }

    [Fact]
    public async Task CreateAsync_NullCommand_Throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _service.CreateAsync(null!, CancellationToken.None));
    }
}
