using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Properties;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Domain;

public class PropertyTests
{
    private static readonly DateTime Now = TestData.UtcNow;
    private static readonly Guid CustomerId = Guid.NewGuid();

    [Fact]
    public void Create_Valid_StoresTrimmedValues()
    {
        var property = Property.Create(CustomerId, " 22 Queen Street ", " Auckland Central ", " Auckland ", " 1010 ", " Gate code 1234 ", Now);

        Assert.NotEqual(Guid.Empty, property.Id);
        Assert.Equal(CustomerId, property.CustomerId);
        Assert.Equal("22 Queen Street", property.StreetAddress);
        Assert.Equal("Auckland Central", property.Suburb);
        Assert.Equal("Auckland", property.City);
        Assert.Equal("1010", property.Postcode);
        Assert.Equal("Gate code 1234", property.AccessNotes);
        Assert.Equal(Now, property.CreatedAtUtc);
    }

    [Fact]
    public void Create_OptionalValuesMissing_Succeeds()
    {
        var property = Property.Create(CustomerId, "5 Hill Avenue", null, "Auckland", null, null, Now);

        Assert.Null(property.Suburb);
        Assert.Null(property.Postcode);
        Assert.Null(property.AccessNotes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_MissingStreetAddress_Throws(string streetAddress)
    {
        Assert.Throws<DomainException>(() => Property.Create(CustomerId, streetAddress, null, "Auckland", null, null, Now));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_MissingCity_Throws(string city)
    {
        Assert.Throws<DomainException>(() => Property.Create(CustomerId, "5 Hill Avenue", null, city, null, null, Now));
    }

    [Fact]
    public void Create_EmptyCustomerId_Throws()
    {
        Assert.Throws<DomainException>(() => Property.Create(Guid.Empty, "5 Hill Avenue", null, "Auckland", null, null, Now));
    }

    [Theory]
    [InlineData("123")]
    [InlineData("12345")]
    [InlineData("12a4")]
    [InlineData("10 1")]
    public void Create_InvalidPostcode_Throws(string postcode)
    {
        var exception = Assert.Throws<DomainException>(
            () => Property.Create(CustomerId, "5 Hill Avenue", null, "Auckland", postcode, null, Now));

        Assert.Contains("Postcode", exception.Message);
    }
}
