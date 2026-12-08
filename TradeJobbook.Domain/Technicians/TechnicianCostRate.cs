using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.Technicians;

/// <summary>
/// What an hour of a technician's time costs the business (not what it charges), from a New Zealand date onwards.
/// Labour on a date is costed at the rate with the latest <see cref="EffectiveFrom"/> on or before that date, so adding
/// a new rate never changes the cost of earlier work. Added through <see cref="Technician.AddCostRate"/>.
/// </summary>
public sealed class TechnicianCostRate
{
    public Guid Id { get; private set; }
    public Guid TechnicianId { get; private set; }

    /// <summary>NZD per hour, excluding GST.</summary>
    public decimal HourlyRate { get; private set; }

    /// <summary>The first New Zealand date this rate applies to.</summary>
    public DateOnly EffectiveFrom { get; private set; }

    public Guid CreatedByUserId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    // Required by Entity Framework Core when loading from the database.
    private TechnicianCostRate()
    {
    }

    internal static TechnicianCostRate Create(
        Guid technicianId, decimal hourlyRate, DateOnly effectiveFrom, Guid createdByUserId, DateTime utcNow)
    {
        return new TechnicianCostRate
        {
            Id = Guid.NewGuid(),
            TechnicianId = Guard.NotEmpty(technicianId, "Technician"),
            HourlyRate = Money.HourlyRate(hourlyRate),
            EffectiveFrom = effectiveFrom,
            CreatedByUserId = Guard.NotEmpty(createdByUserId, "Set by"),
            CreatedAtUtc = Guard.Utc(utcNow, nameof(utcNow))
        };
    }
}
