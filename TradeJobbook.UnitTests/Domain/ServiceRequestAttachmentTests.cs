using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Domain;

public class ServiceRequestAttachmentTests
{
    private static ServiceRequest NewRequest()
    {
        var customer = TestData.NewCustomer();
        var tradeType = TestData.NewTradeType();

        return ServiceRequest.Create(
            "SR-000001", customer, TestData.NewProperty(customer), tradeType, TestData.NewCategory(tradeType),
            "Blocked sink", "Kitchen sink is blocked", ServiceRequestPriority.Normal, ServiceRequestSource.Email,
            null, TestData.UtcNow);
    }

    private static ServiceRequestAttachment AddPhoto(
        ServiceRequest request, string contentType = "image/jpeg", long sizeBytes = 1000, string fileName = "photo.jpg") =>
        request.AddAttachment(fileName, $"2026/11/{Guid.NewGuid():N}.jpg", contentType, sizeBytes, TestData.UtcNow);

    [Theory]
    [InlineData("image/jpeg", "image/jpeg")]
    [InlineData("image/png", "image/png")]
    [InlineData("image/heic", "image/heic")]
    [InlineData("IMAGE/JPEG", "image/jpeg")]
    public void AddAttachment_AllowedType_IsStoredInLowerCase(string contentType, string expected)
    {
        var attachment = AddPhoto(NewRequest(), contentType);

        Assert.Equal(expected, attachment.ContentType);
    }

    [Theory]
    [InlineData("application/pdf")]
    [InlineData("image/gif")]
    [InlineData("")]
    public void AddAttachment_UnsupportedType_Throws(string contentType)
    {
        var request = NewRequest();

        Assert.Throws<DomainException>(() => AddPhoto(request, contentType));
        Assert.Empty(request.Attachments);
    }

    [Fact]
    public void AddAttachment_EmptyFile_Throws()
    {
        Assert.Throws<DomainException>(() => AddPhoto(NewRequest(), sizeBytes: 0));
    }

    [Fact]
    public void AddAttachment_OverTenMegabytes_Throws()
    {
        Assert.Throws<DomainException>(
            () => AddPhoto(NewRequest(), sizeBytes: ServiceRequestAttachment.MaxFileSizeBytes + 1));
    }

    [Fact]
    public void AddAttachment_ExactlyTenMegabytes_Succeeds()
    {
        var attachment = AddPhoto(NewRequest(), sizeBytes: ServiceRequestAttachment.MaxFileSizeBytes);

        Assert.Equal(10 * 1024 * 1024, attachment.FileSizeBytes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void AddAttachment_BlankFileName_Throws(string fileName)
    {
        Assert.Throws<DomainException>(() => AddPhoto(NewRequest(), fileName: fileName));
    }

    [Fact]
    public void AddAttachment_EleventhPhoto_ThrowsAndKeepsTen()
    {
        var request = NewRequest();

        for (var i = 0; i < ServiceRequest.MaxAttachments; i++)
        {
            AddPhoto(request);
        }

        var exception = Assert.Throws<DomainException>(() => AddPhoto(request));

        Assert.Contains("at most 10 photos", exception.Message);
        Assert.Equal(10, request.Attachments.Count);
    }

    [Fact]
    public void AddAttachment_IsLinkedToRequestWithFileDetails()
    {
        var request = NewRequest();

        var attachment = request.AddAttachment(" sink.jpg ", "2026/11/abc.jpg", "image/jpeg", 2048, TestData.UtcNow);

        Assert.Equal(request.Id, attachment.ServiceRequestId);
        Assert.Equal("sink.jpg", attachment.OriginalFileName);
        Assert.Equal("2026/11/abc.jpg", attachment.StoragePath);
        Assert.Equal(2048, attachment.FileSizeBytes);
        Assert.Equal(TestData.UtcNow, attachment.UploadedAtUtc);
        Assert.Same(attachment, Assert.Single(request.Attachments));
    }
}
