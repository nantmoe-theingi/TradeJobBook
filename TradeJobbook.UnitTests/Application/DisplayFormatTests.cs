using TradeJobbook.Application.Common;

namespace TradeJobbook.UnitTests.Application;

public class DisplayFormatTests
{
    [Theory]
    [InlineData("Jane", "Smith", null, "Jane Smith")]
    [InlineData("Jane", null, null, "Jane")]
    [InlineData(null, null, "Acme Ltd", "Acme Ltd")]
    [InlineData("Jane", "Smith", "Acme Ltd", "Jane Smith (Acme Ltd)")]
    [InlineData(" ", null, "Acme Ltd", "Acme Ltd")]
    public void CustomerName_UsesThePersonAndOrCompany(string? first, string? last, string? company, string expected)
    {
        Assert.Equal(expected, DisplayFormat.CustomerName(first, last, company));
    }

    [Theory]
    [InlineData("22 Queen Street", "Auckland Central", "Auckland", "1010", "22 Queen Street, Auckland Central, Auckland 1010")]
    [InlineData("22 Queen Street", null, "Auckland", null, "22 Queen Street, Auckland")]
    [InlineData("5 Beach Road", " ", "Takapuna", "0622", "5 Beach Road, Takapuna 0622")]
    public void Address_LeavesOutBlankParts(string street, string? suburb, string city, string? postcode, string expected)
    {
        Assert.Equal(expected, DisplayFormat.Address(street, suburb, city, postcode));
    }
}
