using TradeJobbook.Application.ServiceRequests;

namespace TradeJobbook.Api.Models.ServiceRequests;

public sealed record ServiceRequestResponse(
    Guid Id,
    string ReferenceNumber,
    Guid CustomerId,
    Guid PropertyId,
    Guid TradeTypeId,
    Guid ServiceCategoryId,
    string Title,
    string Description,
    string Priority,
    string Source,
    DateOnly? PreferredServiceDate,
    string Status,
    DateTime CreatedAtUtc,
    IReadOnlyList<ServiceRequestAttachmentResponse> Attachments)
{
    // Enums are returned as names ("High", "Phone", "New") so the API is readable and stable if values are added.
    public static ServiceRequestResponse From(ServiceRequestResult result) => new(
        result.Id,
        result.ReferenceNumber,
        result.CustomerId,
        result.PropertyId,
        result.TradeTypeId,
        result.ServiceCategoryId,
        result.Title,
        result.Description,
        result.Priority.ToString(),
        result.Source.ToString(),
        result.PreferredServiceDate,
        result.Status.ToString(),
        result.CreatedAtUtc,
        result.Attachments.Select(ServiceRequestAttachmentResponse.From).ToList());
}

/// <summary>Attachment details. The internal storage path is never returned.</summary>
public sealed record ServiceRequestAttachmentResponse(
    Guid Id,
    string OriginalFileName,
    string ContentType,
    long FileSizeBytes,
    DateTime UploadedAtUtc)
{
    public static ServiceRequestAttachmentResponse From(ServiceRequestAttachmentResult result) => new(
        result.Id,
        result.OriginalFileName,
        result.ContentType,
        result.FileSizeBytes,
        result.UploadedAtUtc);
}
