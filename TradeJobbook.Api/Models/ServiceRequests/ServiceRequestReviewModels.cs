using System.Text.Json.Serialization;
using TradeJobbook.Api.Models.Common;
using TradeJobbook.Application.ServiceRequests;
using TradeJobbook.Application.WorkOrders;
using TradeJobbook.Domain.ServiceRequests;

namespace TradeJobbook.Api.Models.ServiceRequests;

/// <summary>One row of the request inbox. Enums are returned as names ("New", "High").</summary>
public sealed record ServiceRequestSummaryResponse(
    Guid Id,
    string ReferenceNumber,
    string Status,
    string Priority,
    string Title,
    string CustomerName,
    string PropertyAddress,
    string TradeTypeName,
    string ServiceCategoryName,
    DateOnly? PreferredServiceDate,
    int AttachmentCount,
    DateTime CreatedAtUtc)
{
    public static ServiceRequestSummaryResponse From(ServiceRequestSummary summary) => new(
        summary.Id,
        summary.ReferenceNumber,
        summary.Status.ToString(),
        summary.Priority.ToString(),
        summary.Title,
        summary.CustomerName,
        summary.PropertyAddress,
        summary.TradeTypeName,
        summary.ServiceCategoryName,
        summary.PreferredServiceDate,
        summary.AttachmentCount,
        summary.CreatedAtUtc);
}

/// <summary>
/// A request with everything needed to review it. Photos are downloaded from
/// GET /api/service-requests/{id}/attachments/{attachmentId}. Review and Conversion are null until those happen.
/// </summary>
public sealed record ServiceRequestDetailsResponse(
    Guid Id,
    string ReferenceNumber,
    string Status,
    string Priority,
    string Source,
    string Title,
    string Description,
    DateOnly? PreferredServiceDate,
    DateTime CreatedAtUtc,
    CustomerSummaryResponse Customer,
    PropertySummaryResponse Property,
    NamedReferenceResponse TradeType,
    NamedReferenceResponse ServiceCategory,
    IReadOnlyList<ServiceRequestAttachmentResponse> Attachments,
    ServiceRequestReviewResponse? Review,
    ServiceRequestConversionResponse? Conversion)
{
    public static ServiceRequestDetailsResponse From(ServiceRequestDetails details) => new(
        details.Id,
        details.ReferenceNumber,
        details.Status.ToString(),
        details.Priority.ToString(),
        details.Source.ToString(),
        details.Title,
        details.Description,
        details.PreferredServiceDate,
        details.CreatedAtUtc,
        CustomerSummaryResponse.From(details.Customer),
        PropertySummaryResponse.From(details.Property),
        NamedReferenceResponse.From(details.TradeType),
        NamedReferenceResponse.From(details.ServiceCategory),
        details.Attachments.Select(ServiceRequestAttachmentResponse.From).ToList(),
        details.Review is { } review
            ? new ServiceRequestReviewResponse(review.ReviewedAtUtc, review.ReviewedByUserId, review.ReviewedByName, review.Note)
            : null,
        details.Conversion is { } conversion
            ? new ServiceRequestConversionResponse(
                conversion.ConvertedAtUtc, conversion.ConvertedByUserId, conversion.ConvertedByName,
                conversion.WorkOrderId, conversion.WorkOrderReferenceNumber)
            : null);
}

public sealed record ServiceRequestReviewResponse(DateTime ReviewedAtUtc, Guid ReviewedByUserId, string ReviewedByName, string? Note);

public sealed record ServiceRequestConversionResponse(
    DateTime ConvertedAtUtc, Guid ConvertedByUserId, string ConvertedByName, Guid WorkOrderId, string WorkOrderReferenceNumber);

/// <summary>Request body for marking a request reviewed. The note is optional (up to 500 characters).</summary>
public sealed record ReviewServiceRequestRequest(string? Note);

/// <summary>
/// Request body for converting a reviewed request into a work order. Every field is optional: leave it out to use the
/// request's value (or 60 minutes for the estimate). Values given here correct the work order only, never the request.
/// </summary>
public sealed record ConvertServiceRequestRequest(
    Guid? TradeTypeId,
    Guid? ServiceCategoryId,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] ServiceRequestPriority? Priority,
    string? Title,
    string? Description,
    int? EstimatedDurationMinutes)
{
    public ConvertServiceRequestCommand ToCommand() =>
        new(TradeTypeId, ServiceCategoryId, Priority, Title, Description, EstimatedDurationMinutes);
}
