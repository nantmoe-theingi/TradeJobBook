using TradeJobbook.Application.Common;
using TradeJobbook.Application.Properties;
using TradeJobbook.Domain.Common;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Application;

public class PropertyServiceTests
{
    private readonly InMemoryCustomerRepository _customers = new();
    private readonly InMemoryPropertyRepository _properties = new();
    private readonly PropertyService _service;

    public PropertyServiceTests()
    {
        _service = new PropertyService(_customers, _properties, new FixedTimeProvider(TestData.UtcNow));
    }

    [Fact]
    public async Task RegisterAsync_ExistingCustomer_SavesAndReturnsProperty()
    {
        var customer = TestData.NewCustomer();
        _customers.Customers.Add(customer);

        var result = await _service.RegisterAsync(
            new RegisterPropertyCommand(customer.Id, "22 Queen Street", "Auckland Central", "Auckland", "1010", "Dog on site"),
            CancellationToken.None);

        var saved = Assert.Single(_properties.Properties);
        Assert.Equal(saved.Id, result.Id);
        Assert.Equal(customer.Id, result.CustomerId);
        Assert.Equal("22 Queen Street", result.StreetAddress);
        Assert.Equal("Dog on site", result.AccessNotes);
        Assert.Equal(TestData.UtcNow, result.CreatedAtUtc);
    }

    [Fact]
    public async Task RegisterAsync_UnknownCustomer_ThrowsNotFoundAndSavesNothing()
    {
        var unknownCustomerId = Guid.NewGuid();

        var exception = await Assert.ThrowsAsync<NotFoundException>(() => _service.RegisterAsync(
            new RegisterPropertyCommand(unknownCustomerId, "22 Queen Street", null, "Auckland", null, null),
            CancellationToken.None));

        Assert.Equal("Customer", exception.EntityName);
        Assert.Equal(unknownCustomerId, exception.Id);
        Assert.Empty(_properties.Properties);
    }

    [Fact]
    public async Task RegisterAsync_InvalidPostcode_ThrowsAndSavesNothing()
    {
        var customer = TestData.NewCustomer();
        _customers.Customers.Add(customer);

        await Assert.ThrowsAsync<DomainException>(() => _service.RegisterAsync(
            new RegisterPropertyCommand(customer.Id, "22 Queen Street", null, "Auckland", "12a4", null),
            CancellationToken.None));

        Assert.Empty(_properties.Properties);
    }

    [Fact]
    public async Task ListByCustomerAsync_ReturnsOnlyThatCustomersProperties()
    {
        var jane = TestData.NewCustomer("Jane", "Smith");
        var bob = TestData.NewCustomer("Bob", "Brown");
        var janesProperty = TestData.NewProperty(jane);
        _properties.Properties.AddRange([janesProperty, TestData.NewProperty(bob)]);

        var results = await _service.ListByCustomerAsync(jane.Id, CancellationToken.None);

        var result = Assert.Single(results);
        Assert.Equal(janesProperty.Id, result.Id);
        Assert.Equal(jane.Id, result.CustomerId);
    }
}
