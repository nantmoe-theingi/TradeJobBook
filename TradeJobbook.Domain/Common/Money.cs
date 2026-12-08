using System.Globalization;

namespace TradeJobbook.Domain.Common;

/// <summary>
/// Rules for the money amounts used in job costing (Scenario 4): New Zealand dollars excluding GST, in dollars and
/// cents, never negative. Amounts are stored as exact decimals, never floating point.
/// </summary>
public static class Money
{
    /// <summary>The largest customer charge, unit cost or cost-line amount.</summary>
    public const decimal MaxAmount = 999_999.99m;

    /// <summary>The largest hourly cost rate for a technician.</summary>
    public const decimal MaxHourlyRate = 500.00m;

    /// <summary>Checks a customer charge, unit cost or cost-line amount.</summary>
    public static decimal Amount(decimal value, string fieldName) => Validate(value, MaxAmount, fieldName);

    /// <summary>Checks a technician's hourly cost rate.</summary>
    public static decimal HourlyRate(decimal value) => Validate(value, MaxHourlyRate, "Hourly cost rate");

    private static decimal Validate(decimal value, decimal max, string fieldName)
    {
        if (value < 0 || value > max || decimal.Round(value, 2) != value)
        {
            throw new DomainException(
                $"{fieldName} must be between $0.00 and ${max.ToString("N2", CultureInfo.InvariantCulture)}, in dollars and cents.");
        }

        return value;
    }
}

/// <summary>A money amount before and after a change, for the audit record. The old amount is null if none was set.</summary>
public sealed record AmountChange(decimal? OldAmount, decimal NewAmount)
{
    public bool HasChanged => OldAmount != NewAmount;
}
