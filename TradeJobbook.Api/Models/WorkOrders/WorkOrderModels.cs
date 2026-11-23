using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using TradeJobbook.Api.Models.Common;
using TradeJobbook.Application.WorkOrders;
using TradeJobbook.Domain.ServiceRequests;

namespace TradeJobbook.Api.Models.WorkOrders;

/// <summary>
/// One row of the work order list. Enums are returned as names ("Draft", "InProgress", "High"). Technician and
/// appointment are the scheduled visit's, or else the latest completed visit's; null if there has been no visit.
/// </summary>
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
    DateTime CreatedAtUtc,
    string? TechnicianName,
    DateTime? AppointmentStartUtc,
    DateTime? AppointmentEndUtc)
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
        summary.CreatedAtUtc,
        summary.TechnicianName,
        summary.AppointmentStartUtc,
        summary.AppointmentEndUtc);
}

/// <summary>
/// A work order with its original request (by ID and reference), customer, property, status history, current
/// appointment (null unless Scheduled or In progress), cancelled and completed appointments, and the work done.
/// Status is Draft, Scheduled, InProgress, OnHold or Completed.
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
    IReadOnlyList<AppointmentResponse> CancelledAppointments,
    IReadOnlyList<AppointmentResponse> CompletedAppointments,
    WorkDoneResponse WorkDone)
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
        details.CancelledAppointments.Select(AppointmentResponse.From).ToList(),
        details.CompletedAppointments.Select(AppointmentResponse.From).ToList(),
        WorkDoneResponse.From(details.WorkDone));
}

/// <summary>
/// What the technicians did across every visit. Photos are downloaded from GET /api/work-orders/{id}/photos/{photoId};
/// storage paths are never returned.
/// </summary>
public sealed record WorkDoneResponse(
    DateTime? StartedAtUtc,
    string? StartedByName,
    DateTime? CompletedAtUtc,
    string? CompletedByName,
    string? CompletionSummary,
    int TotalLabourMinutes,
    IReadOnlyList<WorkDoneLabourResponse> Labour,
    IReadOnlyList<WorkDoneMaterialResponse> Materials,
    IReadOnlyList<WorkDoneNoteResponse> Notes,
    IReadOnlyList<WorkDonePhotoResponse> Photos)
{
    public static WorkDoneResponse From(WorkDoneResult work) => new(
        work.StartedAtUtc,
        work.StartedByName,
        work.CompletedAtUtc,
        work.CompletedByName,
        work.CompletionSummary,
        work.TotalLabourMinutes,
        work.Labour.Select(l => new WorkDoneLabourResponse(l.Id, l.AppointmentId, l.StartUtc, l.EndUtc, l.Note, l.RecordedByName, l.CreatedAtUtc)).ToList(),
        work.Materials.Select(m => new WorkDoneMaterialResponse(m.Id, m.AppointmentId, m.Description, m.Quantity, m.Unit, m.RecordedByName, m.CreatedAtUtc)).ToList(),
        work.Notes.Select(n => new WorkDoneNoteResponse(n.Id, n.AppointmentId, n.Text, n.RecordedByName, n.CreatedAtUtc)).ToList(),
        work.Photos.Select(p => new WorkDonePhotoResponse(
            p.Id, p.AppointmentId, p.OriginalFileName, p.ContentType, p.FileSizeBytes, p.Caption, p.RecordedByName, p.CreatedAtUtc)).ToList());
}

public sealed record WorkDoneLabourResponse(
    Guid Id, Guid AppointmentId, DateTime StartUtc, DateTime EndUtc, string? Note, string RecordedByName, DateTime CreatedAtUtc);

public sealed record WorkDoneMaterialResponse(
    Guid Id, Guid AppointmentId, string Description, decimal Quantity, string Unit, string RecordedByName, DateTime CreatedAtUtc);

public sealed record WorkDoneNoteResponse(Guid Id, Guid AppointmentId, string Text, string RecordedByName, DateTime CreatedAtUtc);

public sealed record WorkDonePhotoResponse(
    Guid Id, Guid AppointmentId, string OriginalFileName, string ContentType, long FileSizeBytes, string? Caption,
    string RecordedByName, DateTime CreatedAtUtc);

/// <summary>
/// An appointment: the current scheduled one, or an earlier cancelled or completed one. A completed visit's Outcome is
/// JobCompleted or NeedsAnotherVisit (with OutcomeReason).
/// </summary>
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
    string? CancellationReason,
    string? Outcome,
    string? OutcomeReason,
    DateTime? CompletedAtUtc,
    Guid? CompletedByUserId,
    string? CompletedByName)
{
    public static AppointmentResponse From(AppointmentResult a) => new(
        a.Id, a.TechnicianId, a.TechnicianName, a.StartUtc, a.EndUtc, a.DurationMinutes, a.Status.ToString(),
        a.CreatedAtUtc, a.CreatedByUserId, a.CreatedByName, a.CancelledAtUtc, a.CancelledByUserId, a.CancelledByName,
        a.CancellationReason, a.Outcome?.ToString(), a.OutcomeReason, a.CompletedAtUtc, a.CompletedByUserId, a.CompletedByName);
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
