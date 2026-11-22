using TradeJobbook.Application.Accounts;
using TradeJobbook.Domain.Technicians;

namespace TradeJobbook.Application.Technicians;

/// <summary>One row of the technician list.</summary>
public sealed record TechnicianSummary(
    Guid Id,
    string DisplayName,
    string Email,
    string? Phone,
    bool IsActive,
    IReadOnlyList<Guid> ServiceCategoryIds);

/// <summary>A technician's profile with their account's name and email.</summary>
public sealed record TechnicianDetails(
    Guid Id,
    Guid UserId,
    string DisplayName,
    string Email,
    string? Phone,
    bool IsActive,
    DateTime CreatedAtUtc,
    IReadOnlyList<Guid> ServiceCategoryIds,
    IReadOnlyList<WorkingHoursBlock> WorkingHours,
    IReadOnlyList<TimeOffResult> TimeOff);

public sealed record TimeOffResult(Guid Id, DateTime StartUtc, DateTime EndUtc, string Reason)
{
    public static TimeOffResult From(TechnicianTimeOff timeOff) =>
        new(timeOff.Id, timeOff.StartUtc, timeOff.EndUtc, timeOff.Reason);
}

/// <summary>A new technician and the temporary password to show once to the person who added them.</summary>
public sealed record CreatedTechnicianResult(TechnicianDetails Technician, TemporaryPassword TemporaryPassword);

/// <summary>A technician's profile, read-only, with the name from their account.</summary>
public sealed record TechnicianProfile(Technician Technician, string DisplayName);
