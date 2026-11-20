using System.Text.RegularExpressions;
using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.Customers;

/// <summary>
/// A person or company that requests services. Phone and email are not required to be unique.
/// </summary>
public sealed class Customer
{
    public const int NameMaxLength = 100;
    public const int CompanyNameMaxLength = 200;
    public const int PhoneMaxLength = 30;
    public const int EmailMaxLength = 254;
    public const int NotesMaxLength = 2000;

    private static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);
    private static readonly Regex PhonePattern = new(@"^[0-9+\-() ]+$", RegexOptions.Compiled);

    public Guid Id { get; private set; }
    public string? FirstName { get; private set; }
    public string? LastName { get; private set; }
    public string? CompanyName { get; private set; }
    public string? Phone { get; private set; }
    public string? Email { get; private set; }
    public string? Notes { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    // Required by Entity Framework Core when loading from the database.
    private Customer()
    {
    }

    public static Customer Create(
        string? firstName,
        string? lastName,
        string? companyName,
        string? phone,
        string? email,
        string? notes,
        DateTime utcNow)
    {
        var customer = new Customer
        {
            Id = Guid.NewGuid(),
            FirstName = Guard.Optional(firstName, NameMaxLength, "First name"),
            LastName = Guard.Optional(lastName, NameMaxLength, "Last name"),
            CompanyName = Guard.Optional(companyName, CompanyNameMaxLength, "Company name"),
            Phone = Guard.Optional(phone, PhoneMaxLength, "Phone"),
            Email = Guard.Optional(email, EmailMaxLength, "Email"),
            Notes = Guard.Optional(notes, NotesMaxLength, "Notes"),
            CreatedAtUtc = Guard.Utc(utcNow, "Created date")
        };

        customer.EnsureNameIsValid();
        customer.EnsureContactIsValid();

        return customer;
    }

    private void EnsureNameIsValid()
    {
        var hasFirstName = FirstName is not null;
        var hasLastName = LastName is not null;

        if (hasFirstName != hasLastName)
        {
            throw new DomainException("First name and last name must be provided together.");
        }

        if (!hasFirstName && CompanyName is null)
        {
            throw new DomainException("Either a first and last name or a company name is required.");
        }
    }

    private void EnsureContactIsValid()
    {
        if (Phone is null && Email is null)
        {
            throw new DomainException("At least one contact method (phone or email) is required.");
        }

        if (Phone is not null && !PhonePattern.IsMatch(Phone))
        {
            throw new DomainException("Phone may only contain digits, spaces, and the characters + - ( ).");
        }

        if (Email is not null && !EmailPattern.IsMatch(Email))
        {
            throw new DomainException("Email is not in a valid format.");
        }
    }
}
