using TradeJobbook.Domain.ServiceRequests;

namespace TradeJobbook.Application.ServiceRequests;

/// <summary>
/// Input for creating a service request. Validation rules are enforced by the ServiceRequest entity.
/// </summary>
public sealed record CreateServiceRequestCommand(
    Guid CustomerId,
    Guid PropertyId,
    Guid TradeTypeId,
    Guid ServiceCategoryId,
    string Title,
    string Description,
    ServiceRequestPriority Priority,
    ServiceRequestSource Source,
    DateOnly? PreferredServiceDate,
    IReadOnlyList<AttachmentInput> Attachments);
