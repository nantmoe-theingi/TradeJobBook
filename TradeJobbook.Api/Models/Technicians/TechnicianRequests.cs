using System.Text.Json.Serialization;
using TradeJobbook.Application.Technicians;
using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Technicians;

namespace TradeJobbook.Api.Models.Technicians;

/// <summary>
/// Request body for adding a technician. Creates the Technician sign-in account and profile together; the response
/// contains a temporary password that is shown only once.
/// </summary>
public sealed record CreateTechnicianRequest(string? Email, string? DisplayName, string? Phone)
{
    public CreateTechnicianCommand ToCommand() => new(Email, DisplayName, Phone);
}

/// <summary>Request body for changing a technician's name and phone. The email address can't be changed here.</summary>
public sealed record UpdateTechnicianRequest(string? DisplayName, string? Phone)
{
    public UpdateTechnicianDetailsCommand ToCommand() => new(DisplayName, Phone);
}

/// <summary>The complete list of service categories the technician is qualified for; replaces the current skills.</summary>
public sealed record SetTechnicianSkillsRequest(IReadOnlyList<Guid>? ServiceCategoryIds)
{
    public SetTechnicianSkillsCommand ToCommand() => new(ServiceCategoryIds ?? []);
}

/// <summary>The complete weekly working hours (New Zealand time); weekdays left out become days off.</summary>
public sealed record SetWorkingHoursRequest(IReadOnlyList<WorkingHoursDayRequest>? Days)
{
    public SetTechnicianWorkingHoursCommand ToCommand() =>
        new((Days ?? []).Select(d => new WorkingHoursBlock(d.DayOfWeek, d.StartTime, d.EndTime)).ToList());
}

/// <summary>One weekday's hours, for example { "dayOfWeek": "Monday", "startTime": "08:00", "endTime": "17:00" }.</summary>
public sealed record WorkingHoursDayRequest(
    [property: JsonConverter(typeof(JsonStringEnumConverter<DayOfWeek>))] DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime);

/// <summary>A period of time off. Times include their UTC offset and are stored in UTC.</summary>
public sealed record AddTimeOffRequest(DateTimeOffset? Start, DateTimeOffset? End, string? Reason)
{
    public AddTimeOffCommand ToCommand() => new(
        Start?.UtcDateTime ?? throw new DomainException("Time off start is required."),
        End?.UtcDateTime ?? throw new DomainException("Time off end is required."),
        Reason);
}
