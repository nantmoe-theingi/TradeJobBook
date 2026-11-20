using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Customers;
using TradeJobbook.Domain.Properties;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.Trades;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Domain;

public class ServiceRequestTests
{
    /// <summary>Creates a request from valid defaults; each test overrides only what it is checking.</summary>
    private static ServiceRequest CreateRequest(
        string referenceNumber = "SR-000001",
        Customer? customer = null,
        Property? property = null,
        TradeType? tradeType = null,
        ServiceCategory? category = null,
        string title = "Blocked sink",
        string description = "Kitchen sink is blocked",
        ServiceRequestPriority priority = ServiceRequestPriority.High,
        ServiceRequestSource source = ServiceRequestSource.Phone,
        DateOnly? preferredServiceDate = null,
        DateTime? utcNow = null)
    {
        customer ??= TestData.NewCustomer();
        property ??= TestData.NewProperty(customer);
        tradeType ??= TestData.NewTradeType();
        category ??= TestData.NewCategory(tradeType);

        return ServiceRequest.Create(
            referenceNumber, customer, property, tradeType, category, title, description,
            priority, source, preferredServiceDate, utcNow ?? TestData.UtcNow);
    }

    [Fact]
    public void Create_Valid_StartsAsNewWithGivenValues()
    {
        var customer = TestData.NewCustomer();
        var property = TestData.NewProperty(customer);
        var tradeType = TestData.NewTradeType();
        var category = TestData.NewCategory(tradeType);

        var request = CreateRequest("SR-000042", customer, property, tradeType, category, title: "  Blocked sink  ");

        Assert.NotEqual(Guid.Empty, request.Id);
        Assert.Equal("SR-000042", request.ReferenceNumber);
        Assert.Equal(ServiceRequestStatus.New, request.Status);
        Assert.Equal(customer.Id, request.CustomerId);
        Assert.Equal(property.Id, request.PropertyId);
        Assert.Equal(tradeType.Id, request.TradeTypeId);
        Assert.Equal(category.Id, request.ServiceCategoryId);
        Assert.Equal("Blocked sink", request.Title);
        Assert.Equal(ServiceRequestPriority.High, request.Priority);
        Assert.Equal(ServiceRequestSource.Phone, request.Source);
        Assert.Equal(TestData.UtcNow, request.CreatedAtUtc);
        Assert.Empty(request.Attachments);
    }

    [Fact]
    public void Create_PropertyOfAnotherCustomer_Throws()
    {
        var customer = TestData.NewCustomer("Jane", "Smith");
        var otherCustomersProperty = TestData.NewProperty(TestData.NewCustomer("Bob", "Brown"));

        var exception = Assert.Throws<DomainException>(
            () => CreateRequest(customer: customer, property: otherCustomersProperty));

        Assert.Contains("property does not belong", exception.Message);
    }

    [Fact]
    public void Create_CategoryOfAnotherTradeType_Throws()
    {
        var plumbing = TestData.NewTradeType("Plumbing");
        var electricalCategory = TestData.NewCategory(TestData.NewTradeType("Electrical"), "Lighting");

        var exception = Assert.Throws<DomainException>(
            () => CreateRequest(tradeType: plumbing, category: electricalCategory));

        Assert.Contains("category does not belong", exception.Message);
    }

    [Fact]
    public void Create_InactiveTradeType_Throws()
    {
        var tradeType = TestData.NewTradeType();
        var category = TestData.NewCategory(tradeType);
        tradeType.Deactivate();

        Assert.Throws<DomainException>(() => CreateRequest(tradeType: tradeType, category: category));
    }

    [Fact]
    public void Create_InactiveCategory_Throws()
    {
        var tradeType = TestData.NewTradeType();
        var category = TestData.NewCategory(tradeType);
        category.Deactivate();

        Assert.Throws<DomainException>(() => CreateRequest(tradeType: tradeType, category: category));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankTitle_Throws(string title)
    {
        Assert.Throws<DomainException>(() => CreateRequest(title: title));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankDescription_Throws(string description)
    {
        Assert.Throws<DomainException>(() => CreateRequest(description: description));
    }

    [Fact]
    public void Create_BlankReferenceNumber_Throws()
    {
        Assert.Throws<DomainException>(() => CreateRequest(referenceNumber: " "));
    }

    [Fact]
    public void Create_TitleTooLong_Throws()
    {
        Assert.Throws<DomainException>(() => CreateRequest(title: new string('x', ServiceRequest.TitleMaxLength + 1)));
    }

    [Fact]
    public void Create_UndefinedPriority_Throws()
    {
        Assert.Throws<DomainException>(() => CreateRequest(priority: (ServiceRequestPriority)99));
    }

    [Fact]
    public void Create_UnsetSource_Throws()
    {
        Assert.Throws<DomainException>(() => CreateRequest(source: default));
    }

    [Fact]
    public void Create_NoPreferredDate_Succeeds()
    {
        Assert.Null(CreateRequest(preferredServiceDate: null).PreferredServiceDate);
    }

    [Fact]
    public void Create_PreferredDateTodayInNewZealand_Succeeds()
    {
        var request = CreateRequest(preferredServiceDate: TestData.NzToday);

        Assert.Equal(TestData.NzToday, request.PreferredServiceDate);
    }

    [Fact]
    public void Create_PreferredDateYesterdayInNewZealand_Throws()
    {
        Assert.Throws<DomainException>(() => CreateRequest(preferredServiceDate: TestData.NzToday.AddDays(-1)));
    }

    [Fact]
    public void Create_AfterMidnightInNewZealand_UsesNewZealandDate()
    {
        // 11:30 UTC on 20 November is 00:30 on 21 November in Auckland (UTC+13).
        var utcNow = new DateTime(2026, 11, 20, 11, 30, 0, DateTimeKind.Utc);

        // 20 November is still "today" in UTC, but already yesterday in New Zealand.
        Assert.Throws<DomainException>(
            () => CreateRequest(preferredServiceDate: new DateOnly(2026, 11, 20), utcNow: utcNow));

        var request = CreateRequest(preferredServiceDate: new DateOnly(2026, 11, 21), utcNow: utcNow);
        Assert.Equal(new DateOnly(2026, 11, 21), request.PreferredServiceDate);
    }
}
