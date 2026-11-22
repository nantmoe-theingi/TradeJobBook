namespace TradeJobbook.Application.Common;

/// <summary>How customers and addresses are shown in lists and detail pages.</summary>
public static class DisplayFormat
{
    /// <summary>"Jane Smith", "Acme Ltd", or "Jane Smith (Acme Ltd)".</summary>
    public static string CustomerName(string? firstName, string? lastName, string? companyName)
    {
        var personName = string.Join(' ', new[] { firstName, lastName }.Where(n => !string.IsNullOrWhiteSpace(n)));

        return (personName.Length > 0, string.IsNullOrWhiteSpace(companyName)) switch
        {
            (true, false) => $"{personName} ({companyName})",
            (true, true) => personName,
            _ => companyName ?? string.Empty
        };
    }

    /// <summary>"22 Queen Street, Auckland Central, Auckland 1010", leaving out parts that are blank.</summary>
    public static string Address(string streetAddress, string? suburb, string city, string? postcode)
    {
        var cityLine = string.IsNullOrWhiteSpace(postcode) ? city : $"{city} {postcode}";

        return string.Join(", ", new[] { streetAddress, suburb, cityLine }.Where(p => !string.IsNullOrWhiteSpace(p)));
    }
}
