using TradeJobbook.Application.Customers;
using TradeJobbook.Domain.Common;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Application;

public class CustomerServiceTests
{
    private readonly InMemoryCustomerRepository _repository = new();
    private readonly CustomerService _service;

    public CustomerServiceTests()
    {
        _service = new CustomerService(_repository, new FixedTimeProvider(TestData.UtcNow));
    }

    [Fact]
    public async Task RegisterAsync_ValidCommand_SavesAndReturnsCustomer()
    {
        var command = new RegisterCustomerCommand("Jane", "Smith", null, "021 555 1234", "jane@example.co.nz", "Prefers mornings");

        var result = await _service.RegisterAsync(command, CancellationToken.None);

        var saved = Assert.Single(_repository.Customers);
        Assert.Equal(saved.Id, result.Id);
        Assert.Equal("Jane", result.FirstName);
        Assert.Equal("jane@example.co.nz", result.Email);
        Assert.Equal("Prefers mornings", result.Notes);
        Assert.Equal(TestData.UtcNow, result.CreatedAtUtc);
    }

    [Fact]
    public async Task RegisterAsync_InvalidCommand_ThrowsAndSavesNothing()
    {
        var command = new RegisterCustomerCommand("Jane", "Smith", null, null, null, null);

        await Assert.ThrowsAsync<DomainException>(() => _service.RegisterAsync(command, CancellationToken.None));

        Assert.Empty(_repository.Customers);
    }

    [Fact]
    public async Task RegisterAsync_NullCommand_Throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _service.RegisterAsync(null!, CancellationToken.None));
    }

    [Fact]
    public async Task SearchAsync_PassesTermAndLimit_AndConvertsResults()
    {
        _repository.Customers.Add(TestData.NewCustomer("Jane", "Smith"));
        _repository.Customers.Add(TestData.NewCustomer("John", "Smithfield"));

        var results = await _service.SearchAsync("smith", CancellationToken.None);

        Assert.Equal("smith", _repository.LastSearchTerm);
        Assert.Equal(CustomerService.MaxSearchResults, _repository.LastMaxResults);
        Assert.Equal(20, CustomerService.MaxSearchResults);
        Assert.Equal(new[] { "Jane", "John" }, results.Select(r => r.FirstName));
        Assert.Equal(_repository.Customers.Select(c => c.Id), results.Select(r => r.Id));
    }
}
