using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.Technicians;

/// <summary>
/// A period when a technician is unavailable. Managed through <see cref="Technician.AddTimeOff"/> and
/// <see cref="Technician.RemoveTimeOff"/>. The reason is private: it is never copied into audit records.
/// </summary>
public sealed class TechnicianTimeOff
{
    public const int ReasonMaxLength = 200;

    public Guid Id { get; private set; }
    public Guid TechnicianId { get; private set; }
    public DateTime StartUtc { get; private set; }
    public DateTime EndUtc { get; private set; }
    public string Reason { get; private set; } = null!;

    // Required by Entity Framework Core when loading from the database.
    private TechnicianTimeOff()
    {
    }

    internal static TechnicianTimeOff Create(Guid technicianId, DateTime startUtc, DateTime endUtc, string reason, DateTime utcNow)
    {
        var start = Guard.Utc(startUtc, "Time off start");
        var end = Guard.Utc(endUtc, "Time off end");
        var now = Guard.Utc(utcNow, nameof(utcNow));

        if (end <= start)
        {
            throw new DomainException("Time off must end after it starts.");
        }

        if (end <= now)
        {
            throw new DomainException("Time off cannot be entirely in the past.");
        }

        return new TechnicianTimeOff
        {
            Id = Guid.NewGuid(),
            TechnicianId = technicianId,
            StartUtc = start,
            EndUtc = end,
            Reason = Guard.Required(reason, ReasonMaxLength, "Time off reason")
        };
    }
}
