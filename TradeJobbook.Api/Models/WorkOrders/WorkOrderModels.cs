using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using TradeJobbook.Api.Models.Common;
using TradeJobbook.Application.WorkOrders;
using TradeJobbook.Domain.ServiceRequests;

namespace TradeJobbook.Api.Models.WorkOrders;

/// <summary>One row of the work order list. Enums are returned as names ("Draft", "High").</summary>
public sealed record WorkOrderSummaryResponse(
    Guid Id,
    string ReferenceNumber,
    string Status,
    string Priority,
    string Title,
    string CustomerName,
    string PropertyAddress,
    string TradeTypeName,
    string ServiceCategoryName,
    int EstimatedDurationMinutes,
    DateTime CreatedAtUtc)
{
    public static WorkOrderSummaryResponse From(WorkOrderSummary summary) => new(
        summary.Id,
        summary.ReferenceNumber,
        summary.Status.ToString(),
        summary.Priority.ToString(),
        summary.Title,
        summary.CustomerName,
        summary.PropertyAddress,
        summary.TradeTypeName,
        summary.ServiceCategoryName,
        summary.EstimatedDurationMinutes,
        summary.CreatedAtUtc);
}

/// <summary>
/// A work order with its original request (by ID and reference), customer, property, status history, current
/// appointment (null while Draft) and cancelled appointments.
/// Send RowVersion back with an edit; it changes every time the work order is saved.
/// </summary>
public sealed record WorkOrderResponse(
    Guid Id,
    string ReferenceNumber,
    string Status,
    string Priority,
    string Title,
    string Description,
    int EstimatedDurationMinutes,
    NamedReferenceResponse TradeType,
    NamedReferenceResponse ServiceCategory,
    CustomerSummaryResponse Customer,
    PropertySummaryResponse Property,
    Guid ServiceRequestId,
    string ServiceRequestReferenceNumber,
    DateTime CreatedAtUtc,
    Guid CreatedByUserId,
    string CreatedByName,
    uint RowVersion,
    IReadOnlyList<WorkOrderStatusChangeResponse> StatusHistory,
    AppointmentResponse? Appointment,
    IReadOnlyList<AppointmentResponse> CancelledAppointments)
{
    public static WorkOrderResponse From(WorkOrderDetails details) => new(
        details.Id,
        details.ReferenceNumber,
        details.Status.ToString(),
        details.Priority.ToString(),
        details.Title,
        details.Description,
        details.EstimatedDurationMinutes,
        NamedReferenceResponse.From(details.TradeType),
        NamedReferenceResponse.From(details.ServiceCategory),
        CustomerSummaryResponse.From(details.Customer),
        PropertySummaryResponse.From(details.Property),
        details.ServiceRequestId,
        details.ServiceRequestReferenceNumber,
        details.CreatedAtUtc,
        details.CreatedByUserId,
        details.CreatedByName,
        details.RowVersion,
        details.StatusHistory
            .Select(c => new WorkOrderStatusChangeResponse(
                c.FromStatus?.ToString(), c.ToStatus.ToString(), c.ChangedAtUtc, c.ChangedByUserId, c.ChangedByName, c.Note))
            .ToList(),
        details.Appointment is { } appointment ? AppointmentResponse.From(appointment) : null,
        details.CancelledAppointments.Select(AppointmentResponse.From).ToList());
}

/// <summary>An appointment: the current scheduled one, or an earlier cancelled one (newest first).</summary>
public sealed record AppointmentResponse(
    Guid Id,
    Guid TechnicianId,
    string TechnicianName,
    DateTime StartUtc,
    DateTime EndUtc,
    int DurationMinutes,
    string Status,
    DateTime CreatedAtUtc,
    Guid CreatedByUserId,
    string CreatedByName,
    DateTime? CancelledAtUtc,
    Guid? CancelledByUserId,
    string? CancelledByName,
    string? CancellationReason)
{
    public static AppointmentResponse From(AppointmentResult a) => new(
        a.Id, a.TechnicianId, a.TechnicianName, a.StartUtc, a.EndUtc, a.DurationMinutes, a.Status.ToString(),
        a.CreatedAtUtc, a.CreatedByUserId, a.CreatedByName, a.CancelledAtUtc, a.CancelledByUserId, a.CancelledByName,
        a.CancellationReason);
}

/// <summary>One status history entry, oldest first. FromStatus is null for the entry made when the work order was created.</summary>
public sealed record WorkOrderStatusChangeResponse(
    string? FromStatus, string ToStatus, DateTime ChangedAtUtc, Guid ChangedByUserId, string ChangedByName, string? Note);

/// <summary>
/// Request body for editing a Draft work order: the full set of job details, plus the RowVersion from when the work
/// order was loaded. A missing field returns 400; a stale RowVersion or a Scheduled work order returns 409.
/// </summary>
public sealed record EditWorkOrderRequest(
    [Required] Guid? TradeTypeId,
    [Required] Guid? ServiceCategoryId,
    [property: JsonConverter(typeof(JsonStringEnumConverter))][Required] ServiceRequestPriority? Priority,
    string? Title,
    string? Description,
    [Required] int? EstimatedDurationMinutes,
    [Required] uint? RowVersion)
{
    // [Required] has already guaranteed the nullable values are present when this is called.
    public EditWorkOrderCommand ToCommand() => new(
        TradeTypeId!.Value,
        ServiceCategoryId!.Value,
        Priority!.Value,
        Title ?? string.Empty,
        Description ?? string.Empty,
        EstimatedDurationMinutes!.Value,
        RowVersion!.Value);
}
