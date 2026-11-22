using TradeJobbook.Application.Technicians;

namespace TradeJobbook.Api.Models.Technicians;

public sealed record TechnicianSummaryResponse(
    Guid Id,
    string DisplayName,
    string Email,
    string? Phone,
    bool IsActive,
    IReadOnlyList<Guid> ServiceCategoryIds)
{
    public static TechnicianSummaryResponse From(TechnicianSummary summary) => new(
        summary.Id, summary.DisplayName, summary.Email, summary.Phone, summary.IsActive, summary.ServiceCategoryIds);
}

/// <summary>A technician's profile. Time off lists only entries that have not yet ended.</summary>
public sealed record TechnicianResponse(
    Guid Id,
    string DisplayName,
    string Email,
    string? Phone,
    bool IsActive,
    DateTime CreatedAtUtc,
    IReadOnlyList<Guid> ServiceCategoryIds,
    IReadOnlyList<WorkingHoursResponse> WorkingHours,
    IReadOnlyList<TimeOffResponse> TimeOff)
{
    public static TechnicianResponse From(TechnicianDetails details) => new(
        details.Id,
        details.DisplayName,
        details.Email,
        details.Phone,
        details.IsActive,
        details.CreatedAtUtc,
        details.ServiceCategoryIds,
        details.WorkingHours.Select(h => new WorkingHoursResponse(h.DayOfWeek.ToString(), h.StartTime, h.EndTime)).ToList(),
        details.TimeOff.Select(TimeOffResponse.From).ToList());
}

/// <summary>One weekday's working hours in New Zealand time, Monday first.</summary>
public sealed record WorkingHoursResponse(string DayOfWeek, TimeOnly StartTime, TimeOnly EndTime);

public sealed record TimeOffResponse(Guid Id, DateTime StartUtc, DateTime EndUtc, string Reason)
{
    public static TimeOffResponse From(TimeOffResult result) => new(result.Id, result.StartUtc, result.EndUtc, result.Reason);
}

/// <summary>The new technician and their temporary password. Shown once; the response is never cached.</summary>
public sealed record CreatedTechnicianResponse(TechnicianResponse Technician, string TemporaryPassword)
{
    // Records print every property by default; never let the password reach a log that way.
    public override string ToString() => $"{nameof(CreatedTechnicianResponse)} {{ Technician = {Technician.Id} }}";
}

/// <summary>A newly issued temporary password. Shown once; the response is never cached.</summary>
public sealed record TemporaryPasswordResponse(string TemporaryPassword)
{
    public override string ToString() => nameof(TemporaryPasswordResponse);
}
