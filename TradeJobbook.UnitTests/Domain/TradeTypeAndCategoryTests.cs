using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Trades;

namespace TradeJobbook.UnitTests.Domain;

public class TradeTypeAndCategoryTests
{
    [Fact]
    public void TradeType_Create_IsActiveWithTrimmedName()
    {
        var tradeType = TradeType.Create(" Plumbing ");

        Assert.NotEqual(Guid.Empty, tradeType.Id);
        Assert.Equal("Plumbing", tradeType.Name);
        Assert.True(tradeType.IsActive);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void TradeType_Create_BlankName_Throws(string name)
    {
        Assert.Throws<DomainException>(() => TradeType.Create(name));
    }

    [Fact]
    public void TradeType_Rename_BlankName_ThrowsAndKeepsOldName()
    {
        var tradeType = TradeType.Create("Plumbing");

        Assert.Throws<DomainException>(() => tradeType.Rename(" "));
        Assert.Equal("Plumbing", tradeType.Name);
    }

    [Fact]
    public void TradeType_DeactivateAndActivate_ChangeStatus()
    {
        var tradeType = TradeType.Create("Plumbing");

        tradeType.Deactivate();
        Assert.False(tradeType.IsActive);

        tradeType.Activate();
        Assert.True(tradeType.IsActive);
    }

    [Fact]
    public void Category_Create_IsActiveAndLinkedToTradeType()
    {
        var tradeTypeId = Guid.NewGuid();

        var category = ServiceCategory.Create(tradeTypeId, " Blocked drain ");

        Assert.Equal(tradeTypeId, category.TradeTypeId);
        Assert.Equal("Blocked drain", category.Name);
        Assert.True(category.IsActive);
    }

    [Fact]
    public void Category_Create_WithoutTradeType_Throws()
    {
        Assert.Throws<DomainException>(() => ServiceCategory.Create(Guid.Empty, "Blocked drain"));
    }

    [Fact]
    public void Category_Create_NameTooLong_Throws()
    {
        var longName = new string('x', ServiceCategory.NameMaxLength + 1);

        Assert.Throws<DomainException>(() => ServiceCategory.Create(Guid.NewGuid(), longName));
    }

    [Fact]
    public void Category_RenameAndDeactivate_Work()
    {
        var category = ServiceCategory.Create(Guid.NewGuid(), "Blocked drain");

        category.Rename("Blocked drain or sink");
        category.Deactivate();

        Assert.Equal("Blocked drain or sink", category.Name);
        Assert.False(category.IsActive);
        Assert.Throws<DomainException>(() => category.Rename(""));
    }
}
