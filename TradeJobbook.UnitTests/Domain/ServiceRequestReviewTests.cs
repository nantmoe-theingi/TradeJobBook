using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Domain;

public class ServiceRequestReviewTests
{
    private static ServiceRequest NewRequest()
    {
        var tradeType = TestData.NewTradeType();
        return TestData.NewRequest(tradeType, TestData.NewCategory(tradeType));
    }

    [Fact]
    public void MarkReviewed_NewRequest_BecomesReviewedAndRecordsWhoAndWhen()
    {
        var request = NewRequest();

        request.MarkReviewed(TestData.AdminUserId, "  Customer confirmed by phone  ", TestData.UtcNow);

        Assert.Equal(ServiceRequestStatus.Reviewed, request.Status);
        Assert.Equal(TestData.AdminUserId, request.ReviewedByUserId);
        Assert.Equal(TestData.UtcNow, request.ReviewedAtUtc);
        Assert.Equal("Customer confirmed by phone", request.ReviewNote);
        Assert.Null(request.ConvertedAtUtc);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void MarkReviewed_NoNote_StoresNull(string? note)
    {
        var request = NewRequest();

        request.MarkReviewed(TestData.AdminUserId, note, TestData.UtcNow);

        Assert.Null(request.ReviewNote);
    }

    [Fact]
    public void MarkReviewed_NoteTooLong_ThrowsAndStaysNew()
    {
        var request = NewRequest();

        Assert.Throws<DomainException>(
            () => request.MarkReviewed(TestData.AdminUserId, new string('a', ServiceRequest.ReviewNoteMaxLength + 1), TestData.UtcNow));

        Assert.Equal(ServiceRequestStatus.New, request.Status);
        Assert.Null(request.ReviewedByUserId);
    }

    [Fact]
    public void MarkReviewed_NoReviewer_ThrowsAndStaysNew()
    {
        var request = NewRequest();

        Assert.Throws<DomainException>(() => request.MarkReviewed(Guid.Empty, null, TestData.UtcNow));

        Assert.Equal(ServiceRequestStatus.New, request.Status);
    }

    [Fact]
    public void MarkReviewed_AlreadyReviewed_Throws()
    {
        var request = NewRequest();
        request.MarkReviewed(TestData.AdminUserId, null, TestData.UtcNow);

        var exception = Assert.Throws<DomainException>(
            () => request.MarkReviewed(TestData.AdminUserId, null, TestData.UtcNow));

        Assert.Contains("Only a new service request", exception.Message);
    }
}
