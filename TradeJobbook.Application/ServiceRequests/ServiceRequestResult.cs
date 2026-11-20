using TradeJobbook.Domain.ServiceRequests;

namespace TradeJobbook.Application.ServiceRequests;

public sealed record ServiceRequestResult(
    Guid Id,
    string ReferenceNumber,
    Guid CustomerId,
    Guid PropertyId,
    Guid TradeTypeId,
    Guid ServiceCategoryId,
    string Title,
    string Description,
    ServiceRequestPriority Priority,
    ServiceRequestSource Source,
    DateOnly? PreferredServiceDate,
    ServiceRequestStatus Status,
    DateTime CreatedAtUtc,
    IReadOnlyList<ServiceRequestAttachmentResult> Attachments)
{
    internal static ServiceRequestResult From(ServiceRequest request) => new(
        request.Id,
        request.ReferenceNumber,
        request.CustomerId,
        request.PropertyId,
        request.TradeTypeId,
        request.ServiceCategoryId,
        request.Title,
        request.Description,
        request.Priority,
        request.Source,
        request.PreferredServiceDate,
        request.Status,
        request.CreatedAtUtc,
        request.Attachments.Select(ServiceRequestAttachmentResult.From).ToList());
}

/// <summary>
/// Attachment details returned to callers. The internal storage path is deliberately not exposed.
/// </summary>
public sealed record ServiceRequestAttachmentResult(
    Guid Id,
    string OriginalFileName,
    string ContentType,
    long FileSizeBytes,
    DateTime UploadedAtUtc)
{
    internal static ServiceRequestAttachmentResult From(ServiceRequestAttachment attachment) => new(
        attachment.Id,
        attachment.OriginalFileName,
        attachment.ContentType,
        attachment.FileSizeBytes,
        attachment.UploadedAtUtc);
}
