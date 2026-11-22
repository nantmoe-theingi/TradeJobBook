using TradeJobbook.Domain.Technicians;

namespace TradeJobbook.Application.Technicians;

public interface ITechnicianRepository
{
    /// <summary>All technicians, active and inactive, ordered by name.</summary>
    Task<IReadOnlyList<TechnicianSummary>> ListAsync(CancellationToken ct);

    /// <summary>The technician's profile and account details, with time off that has not yet ended.</summary>
    Task<TechnicianDetails?> GetDetailsAsync(Guid technicianId, DateTime utcNow, CancellationToken ct);

    /// <summary>
    /// Locks the technician's row until the current transaction ends, then loads the profile with its skills, working
    /// hours and time off. Changes to one technician (and, later, scheduling) therefore can't interleave.
    /// Must be called inside a transaction.
    /// </summary>
    Task<Technician?> GetForUpdateAsync(Guid technicianId, CancellationToken ct);

    /// <summary>
    /// Every technician's profile (skills, working hours, time off) with their name, read-only, for availability checks
    /// and the weekly schedule. Ordered by name.
    /// </summary>
    Task<IReadOnlyList<TechnicianProfile>> ListProfilesAsync(CancellationToken ct);

    /// <summary>The technician profile ID for a sign-in account, or null if the account has no profile.</summary>
    Task<Guid?> GetIdByUserIdAsync(Guid userId, CancellationToken ct);

    /// <summary>True if the account has a technician profile that has been deactivated.</summary>
    Task<bool> IsDeactivatedTechnicianAsync(Guid userId, CancellationToken ct);

    /// <summary>Adds the technician to the current unit of work.</summary>
    void Add(Technician technician);
}
