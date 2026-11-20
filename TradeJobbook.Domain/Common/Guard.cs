namespace TradeJobbook.Domain.Common;

/// <summary>
/// Shared validation checks used by entities to enforce their invariants.
/// </summary>
internal static class Guard
{
    /// <summary>Trims the value and ensures it is present and within the maximum length.</summary>
    public static string Required(string? value, int maxLength, string fieldName)
    {
        var trimmed = value?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainException($"{fieldName} is required.");
        }

        return MaxLength(trimmed, maxLength, fieldName);
    }

    /// <summary>Trims the value, converts blank values to null, and checks the maximum length.</summary>
    public static string? Optional(string? value, int maxLength, string fieldName)
    {
        var trimmed = value?.Trim();

        return string.IsNullOrEmpty(trimmed) ? null : MaxLength(trimmed, maxLength, fieldName);
    }

    public static Guid NotEmpty(Guid id, string fieldName)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException($"{fieldName} is required.");
        }

        return id;
    }

    public static DateTime Utc(DateTime value, string fieldName)
    {
        if (value.Kind != DateTimeKind.Utc)
        {
            throw new DomainException($"{fieldName} must be a UTC timestamp.");
        }

        return value;
    }

    public static TEnum DefinedEnum<TEnum>(TEnum value, string fieldName) where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new DomainException($"{fieldName} has an invalid value.");
        }

        return value;
    }

    private static string MaxLength(string value, int maxLength, string fieldName)
    {
        if (value.Length > maxLength)
        {
            throw new DomainException($"{fieldName} must be {maxLength} characters or fewer.");
        }

        return value;
    }
}
