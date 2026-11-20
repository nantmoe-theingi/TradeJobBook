using TradeJobbook.Application.Trades;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Application;

public class TradeCatalogServiceTests
{
    private readonly InMemoryTradeCatalogRepository _repository = new();
    private readonly TradeCatalogService _service;

    public TradeCatalogServiceTests()
    {
        _service = new TradeCatalogService(_repository);
    }

    [Fact]
    public async Task ListActiveTradeTypesAsync_ConvertsActiveTradeTypes()
    {
        var plumbing = TestData.NewTradeType("Plumbing");
        var electrical = TestData.NewTradeType("Electrical");
        var gas = TestData.NewTradeType("Gas");
        gas.Deactivate();
        _repository.TradeTypes.AddRange([plumbing, electrical, gas]);

        var results = await _service.ListActiveTradeTypesAsync(CancellationToken.None);

        Assert.Equal(
            new[] { (plumbing.Id, "Plumbing"), (electrical.Id, "Electrical") },
            results.Select(r => (r.Id, r.Name)));
    }

    [Fact]
    public async Task ListActiveCategoriesAsync_PassesTradeTypeAndConvertsCategories()
    {
        var plumbing = TestData.NewTradeType("Plumbing");
        var drain = TestData.NewCategory(plumbing, "Blocked drain");
        var hotWater = TestData.NewCategory(plumbing, "Hot water");
        var lighting = TestData.NewCategory(TestData.NewTradeType("Electrical"), "Lighting");
        _repository.Categories.AddRange([drain, hotWater, lighting]);

        var results = await _service.ListActiveCategoriesAsync(plumbing.Id, CancellationToken.None);

        Assert.Equal(plumbing.Id, _repository.LastCategoryListTradeTypeId);
        Assert.Equal(new[] { "Blocked drain", "Hot water" }, results.Select(r => r.Name));
        Assert.All(results, r => Assert.Equal(plumbing.Id, r.TradeTypeId));
        Assert.Equal(new[] { drain.Id, hotWater.Id }, results.Select(r => r.Id));
    }

    [Fact]
    public async Task ListActiveCategoriesAsync_NoCategories_ReturnsEmpty()
    {
        var results = await _service.ListActiveCategoriesAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Empty(results);
    }
}
