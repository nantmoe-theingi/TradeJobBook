using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Technicians;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Domain;

/// <summary>Scenario 4: a technician's hourly cost rates, each from a New Zealand date onwards.</summary>
public class TechnicianCostRateTests
{
    private static readonly Guid UserId = Guid.Parse("b1000000-0000-0000-0000-000000000001");
    private static readonly DateOnly FirstOfDecember = new(2026, 12, 1);
    private static readonly DateOnly FirstOfJanuary = new(2027, 1, 1);

    private readonly Technician _technician = Technician.Create(UserId, null, TestData.UtcNow);

    [Fact]
    public void AddCostRate_RecordsTheRate_FromItsDate_WithWhoSetItAndWhen()
    {
        var rate = _technician.AddCostRate(45.50m, FirstOfDecember, TestData.AdminUserId, TestData.UtcNow);

        Assert.Same(rate, Assert.Single(_technician.CostRates));
        Assert.Equal((_technician.Id, 45.50m, FirstOfDecember), (rate.TechnicianId, rate.HourlyRate, rate.EffectiveFrom));
        Assert.Equal((TestData.AdminUserId, TestData.UtcNow), (rate.CreatedByUserId, rate.CreatedAtUtc));
        Assert.NotEqual(Guid.Empty, rate.Id);
    }

    [Fact]
    public void ANewTechnician_HasNoCostRates()
    {
        Assert.Empty(_technician.CostRates);
        Assert.Null(_technician.CostRateOn(FirstOfDecember));
    }

    [Fact]
    public void CostRateOn_UsesTheLatestRateOnOrBeforeTheDate()
    {
        _technician.AddCostRate(50m, FirstOfJanuary, TestData.AdminUserId, TestData.UtcNow);
        _technician.AddCostRate(45m, FirstOfDecember, TestData.AdminUserId, TestData.UtcNow);

        Assert.Null(_technician.CostRateOn(FirstOfDecember.AddDays(-1)));
        Assert.Equal(45m, _technician.CostRateOn(FirstOfDecember));
        Assert.Equal(45m, _technician.CostRateOn(FirstOfJanuary.AddDays(-1)));
        Assert.Equal(50m, _technician.CostRateOn(FirstOfJanuary));
        Assert.Equal(50m, _technician.CostRateOn(FirstOfJanuary.AddYears(1)));
    }

    [Fact]
    public void AddCostRate_ASecondRateOnTheSameDate_Throws()
    {
        _technician.AddCostRate(45m, FirstOfDecember, TestData.AdminUserId, TestData.UtcNow);

        var exception = Assert.Throws<DomainException>(() =>
            _technician.AddCostRate(48m, FirstOfDecember, TestData.AdminUserId, TestData.UtcNow));

        Assert.Equal("This technician already has a cost rate from 1 Dec 2026. Remove it first to replace it.", exception.Message);
        Assert.Equal(45m, Assert.Single(_technician.CostRates).HourlyRate);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(500)]
    public void AddCostRate_FromZeroToTheMaximum_IsAccepted(decimal hourlyRate)
    {
        var rate = _technician.AddCostRate(hourlyRate, FirstOfDecember, TestData.AdminUserId, TestData.UtcNow);

        Assert.Equal(hourlyRate, rate.HourlyRate);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(500.01)]
    [InlineData(45.555)]
    public void AddCostRate_OutOfRangeOrPartCents_Throws(decimal hourlyRate)
    {
        var exception = Assert.Throws<DomainException>(() =>
            _technician.AddCostRate(hourlyRate, FirstOfDecember, TestData.AdminUserId, TestData.UtcNow));

        Assert.Equal("Hourly cost rate must be between $0.00 and $500.00, in dollars and cents.", exception.Message);
        Assert.Empty(_technician.CostRates);
    }

    [Fact]
    public void AddCostRate_WithoutWhoSetIt_Throws()
    {
        Assert.Throws<DomainException>(() => _technician.AddCostRate(45m, FirstOfDecember, Guid.Empty, TestData.UtcNow));
        Assert.Empty(_technician.CostRates);
    }

    [Fact]
    public void RemoveCostRate_RemovesIt_SoTheEarlierRateAppliesAgain()
    {
        _technician.AddCostRate(45m, FirstOfDecember, TestData.AdminUserId, TestData.UtcNow);
        var mistaken = _technician.AddCostRate(54m, FirstOfJanuary, TestData.AdminUserId, TestData.UtcNow);

        var removed = _technician.RemoveCostRate(mistaken.Id);

        Assert.Same(mistaken, removed);
        Assert.Equal(45m, _technician.CostRateOn(FirstOfJanuary));
    }

    [Fact]
    public void RemoveCostRate_Unknown_ReturnsNull()
    {
        Assert.Null(_technician.RemoveCostRate(Guid.NewGuid()));
    }

    [Fact]
    public void AfterRemovingARate_TheSameDateCanBeUsedAgain()
    {
        var mistaken = _technician.AddCostRate(54m, FirstOfDecember, TestData.AdminUserId, TestData.UtcNow);
        _technician.RemoveCostRate(mistaken.Id);

        _technician.AddCostRate(45m, FirstOfDecember, TestData.AdminUserId, TestData.UtcNow);

        Assert.Equal(45m, _technician.CostRateOn(FirstOfDecember));
    }
}
