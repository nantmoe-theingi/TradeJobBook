using TradeJobbook.Domain.Technicians;

namespace TradeJobbook.Application.Technicians;

public sealed record CreateTechnicianCommand(string? Email, string? DisplayName, string? Phone);

public sealed record UpdateTechnicianDetailsCommand(string? DisplayName, string? Phone);

public sealed record SetTechnicianSkillsCommand(IReadOnlyList<Guid> ServiceCategoryIds);

public sealed record SetTechnicianWorkingHoursCommand(IReadOnlyList<WorkingHoursBlock> Blocks);

public sealed record AddTimeOffCommand(DateTime StartUtc, DateTime EndUtc, string? Reason);
