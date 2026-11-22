using TradeJobbook.Domain.ServiceRequests;

namespace TradeJobbook.Application.WorkOrders;

/// <summary>
/// Converts a reviewed request. Each value left null is taken from the request (or, for the estimated duration, the
/// 60-minute default); a value given here corrects the work order only, never the request.
/// </summary>
public sealed record ConvertServiceRequestCommand(
    Guid? TradeTypeId,
    Guid? ServiceCategoryId,
    ServiceRequestPriority? Priority,
    string? Title,
    string? Description,
    int? EstimatedDurationMinutes);

/// <summary>The full set of job details for a Draft work order, and the row version the form was showing.</summary>
public sealed record EditWorkOrderCommand(
    Guid TradeTypeId,
    Guid ServiceCategoryId,
    ServiceRequestPriority Priority,
    string Title,
    string Description,
    int EstimatedDurationMinutes,
    uint RowVersion);
