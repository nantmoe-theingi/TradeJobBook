using TradeJobbook.Application.Common;
using TradeJobbook.Domain.ServiceRequests;

namespace TradeJobbook.Application.ServiceRequests;

/// <summary>One row of the request inbox.</summary>
public sealed record ServiceRequestSummary(
    Guid Id,
    string ReferenceNumber,
    ServiceRequestStatus Status,
    ServiceRequestPriority Priority,
    string Title,
    string CustomerName,
    string PropertyAddress,
    string TradeTypeName,
    string ServiceCategoryName,
    DateOnly? PreferredServiceDate,
    int AttachmentCount,
    DateTime CreatedAtUtc);

/// <summary>Everything needed to review a request: the job, customer, property, photos, review and conversion.</summary>
public sealed record ServiceRequestDetails(
    Guid Id,
    string ReferenceNumber,
    ServiceRequestStatus Status,
    ServiceRequestPriority Priority,
    ServiceRequestSource Source,
    string Title,
    string Description,
    DateOnly? PreferredServiceDate,
    DateTime CreatedAtUtc,
    CustomerSummary Customer,
    PropertySummary Property,
    NamedReference TradeType,
    NamedReference ServiceCategory,
    IReadOnlyList<ServiceRequestAttachmentResult> Attachments,
    ServiceRequestReviewInfo? Review,
    ServiceRequestConversionInfo? Conversion);

/// <summary>Who reviewed the request and when, with their optional note.</summary>
public sealed record ServiceRequestReviewInfo(DateTime ReviewedAtUtc, Guid ReviewedByUserId, string ReviewedByName, string? Note);

/// <summary>Who converted the request and when, and the work order it became.</summary>
public sealed record ServiceRequestConversionInfo(
    DateTime ConvertedAtUtc, Guid ConvertedByUserId, string ConvertedByName, Guid WorkOrderId, string WorkOrderReferenceNumber);

/// <summary>A stored photo. The storage path is used only to read the file and is never returned to clients.</summary>
public sealed record ServiceRequestAttachmentFile(string StoragePath, string ContentType, string OriginalFileName);

/// <summary>An open photo file to send to the client. The caller disposes the stream.</summary>
public sealed record AttachmentDownload(Stream Content, string ContentType, string FileName);
