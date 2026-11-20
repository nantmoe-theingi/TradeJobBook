using System.Text.RegularExpressions;
using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.Properties;

/// <summary>
/// A service address that belongs to one customer.
/// </summary>
public sealed class Property
{
    public const int StreetAddressMaxLength = 200;
    public const int SuburbMaxLength = 100;
    public const int CityMaxLength = 100;
    public const int PostcodeLength = 4;
    public const int AccessNotesMaxLength = 1000;

    private static readonly Regex PostcodePattern = new(@"^\d{4}$", RegexOptions.Compiled);

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public string StreetAddress { get; private set; } = null!;
    public string? Suburb { get; private set; }
    public string City { get; private set; } = null!;
    public string? Postcode { get; private set; }
    public string? AccessNotes { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    // Required by Entity Framework Core when loading from the database.
    private Property()
    {
    }

    public static Property Create(
        Guid customerId,
        string streetAddress,
        string? suburb,
        string city,
        string? postcode,
        string? accessNotes,
        DateTime utcNow)
    {
        var normalisedPostcode = Guard.Optional(postcode, PostcodeLength, "Postcode");

        if (normalisedPostcode is not null && !PostcodePattern.IsMatch(normalisedPostcode))
        {
            throw new DomainException("Postcode must be four digits.");
        }

        return new Property
        {
            Id = Guid.NewGuid(),
            CustomerId = Guard.NotEmpty(customerId, "Customer"),
            StreetAddress = Guard.Required(streetAddress, StreetAddressMaxLength, "Street address"),
            Suburb = Guard.Optional(suburb, SuburbMaxLength, "Suburb"),
            City = Guard.Required(city, CityMaxLength, "City"),
            Postcode = normalisedPostcode,
            AccessNotes = Guard.Optional(accessNotes, AccessNotesMaxLength, "Access notes"),
            CreatedAtUtc = Guard.Utc(utcNow, "Created date")
        };
    }
}
