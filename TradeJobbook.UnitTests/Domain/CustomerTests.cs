using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Customers;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Domain;

public class CustomerTests
{
    private static readonly DateTime Now = TestData.UtcNow;

    [Fact]
    public void Create_Individual_StoresTrimmedValues()
    {
        var customer = Customer.Create("  Jane ", " Smith ", null, " 021 555 1234 ", " jane@example.co.nz ", null, Now);

        Assert.NotEqual(Guid.Empty, customer.Id);
        Assert.Equal("Jane", customer.FirstName);
        Assert.Equal("Smith", customer.LastName);
        Assert.Equal("021 555 1234", customer.Phone);
        Assert.Equal("jane@example.co.nz", customer.Email);
        Assert.Null(customer.CompanyName);
        Assert.Equal(Now, customer.CreatedAtUtc);
    }

    [Fact]
    public void Create_CompanyOnly_Succeeds()
    {
        var customer = Customer.Create(null, null, "ACME Property Management", null, "accounts@acme.co.nz", null, Now);

        Assert.Equal("ACME Property Management", customer.CompanyName);
        Assert.Null(customer.FirstName);
        Assert.Null(customer.LastName);
    }

    [Fact]
    public void Create_PersonAndCompany_Succeeds()
    {
        var customer = Customer.Create("Jane", "Smith", "ACME Ltd", "09 555 0000", null, null, Now);

        Assert.Equal("Jane", customer.FirstName);
        Assert.Equal("ACME Ltd", customer.CompanyName);
    }

    [Fact]
    public void Create_WithoutNameOrCompany_Throws()
    {
        Assert.Throws<DomainException>(() => Customer.Create(null, null, null, "021", null, null, Now));
    }

    [Theory]
    [InlineData("Jane", null)]
    [InlineData(null, "Smith")]
    [InlineData("Jane", " ")]
    public void Create_PartialPersonalName_Throws(string? firstName, string? lastName)
    {
        // Rejected even when a company name is present: a personal name must be complete or absent.
        Assert.Throws<DomainException>(() => Customer.Create(firstName, lastName, "ACME Ltd", "021", null, null, Now));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(" ", "")]
    public void Create_WithoutAnyContactMethod_Throws(string? phone, string? email)
    {
        Assert.Throws<DomainException>(() => Customer.Create("Jane", "Smith", null, phone, email, null, Now));
    }

    [Theory]
    [InlineData("021 555 1234", null)]
    [InlineData(null, "jane@example.co.nz")]
    public void Create_WithOneContactMethod_Succeeds(string? phone, string? email)
    {
        var customer = Customer.Create("Jane", "Smith", null, phone, email, null, Now);

        Assert.Equal(phone, customer.Phone);
        Assert.Equal(email, customer.Email);
    }

    [Theory]
    [InlineData("plainaddress")]
    [InlineData("jane@example")]
    [InlineData("jane smith@example.com")]
    [InlineData("@example.com")]
    public void Create_InvalidEmail_Throws(string email)
    {
        Assert.Throws<DomainException>(() => Customer.Create("Jane", "Smith", null, null, email, null, Now));
    }

    [Theory]
    [InlineData("call me")]
    [InlineData("021-ABC")]
    [InlineData("021#555")]
    public void Create_InvalidPhone_Throws(string phone)
    {
        Assert.Throws<DomainException>(() => Customer.Create("Jane", "Smith", null, phone, null, null, Now));
    }

    [Theory]
    [InlineData("+64 21 555 1234")]
    [InlineData("(09) 555-0000")]
    public void Create_PhoneWithAllowedSymbols_Succeeds(string phone)
    {
        var customer = Customer.Create("Jane", "Smith", null, phone, null, null, Now);

        Assert.Equal(phone, customer.Phone);
    }

    [Fact]
    public void Create_NameTooLong_Throws()
    {
        var longName = new string('x', Customer.NameMaxLength + 1);

        Assert.Throws<DomainException>(() => Customer.Create(longName, "Smith", null, "021", null, null, Now));
    }

    [Fact]
    public void Create_EmailTooLong_Throws()
    {
        var longEmail = new string('a', Customer.EmailMaxLength) + "@example.com";

        Assert.Throws<DomainException>(() => Customer.Create("Jane", "Smith", null, null, longEmail, null, Now));
    }

    [Fact]
    public void Create_BlankOptionalValues_BecomeNull()
    {
        var customer = Customer.Create("Jane", "Smith", "  ", "021", " ", "", Now);

        Assert.Null(customer.CompanyName);
        Assert.Null(customer.Email);
        Assert.Null(customer.Notes);
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Create_NonUtcTime_Throws(DateTimeKind kind)
    {
        var notUtc = DateTime.SpecifyKind(Now, kind);

        Assert.Throws<DomainException>(() => Customer.Create("Jane", "Smith", null, "021", null, null, notUtc));
    }
}
