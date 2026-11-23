using TradeJobbook.Application.Common;
using TradeJobbook.Application.Scheduling;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.WorkOrders;

namespace TradeJobbook.Application.WorkOrders;

/// <summary>
/// One row of the work order list. Technician and appointment are the scheduled visit's, or else the most recent
/// completed visit's; both are null for a work order that has never had a visit.
/// </summary>
public sealed record WorkOrderSummary(
    Guid Id,
    string ReferenceNumber,
    WorkOrderStatus Status,
    ServiceRequestPriority Priority,
    string Title,
    string CustomerName,
    string PropertyAddress,
    string TradeTypeName,
    string ServiceCategoryName,
    int EstimatedDurationMinutes,
    DateTime CreatedAtUtc,
    string? TechnicianName,
    DateTime? AppointmentStartUtc,
    DateTime? AppointmentEndUtc);

/// <summary>
/// A work order with its customer, property, original request, status history and appointments. <see cref="RowVersion"/> changes
/// whenever the work order is saved; send it back with an edit so a stale form can't overwrite newer changes.
/// </summary>
public sealed record WorkOrderDetails(
    Guid Id,
    string ReferenceNumber,
    WorkOrderStatus Status,
    ServiceRequestPriority Priority,
    string Title,
    string Description,
    int EstimatedDurationMinutes,
    NamedReference TradeType,
    NamedReference ServiceCategory,
    CustomerSummary Customer,
    PropertySummary Property,
    Guid ServiceRequestId,
    string ServiceRequestReferenceNumber,
    DateTime CreatedAtUtc,
    Guid CreatedByUserId,
    string CreatedByName,
    uint RowVersion,
    IReadOnlyList<WorkOrderStatusChangeResult> StatusHistory,
    AppointmentResult? Appointment,
    IReadOnlyList<AppointmentResult> CancelledAppointments,
    IReadOnlyList<AppointmentResult> CompletedAppointments,
    WorkDoneResult WorkDone);

/// <summary>
/// What the technicians did, across every visit: who started and completed the job and when, the summary, labour (with
/// the total), materials, notes and photos. Empty until work is recorded.
/// </summary>
public sealed record WorkDoneResult(
    DateTime? StartedAtUtc,
    string? StartedByName,
    DateTime? CompletedAtUtc,
    string? CompletedByName,
    string? CompletionSummary,
    int TotalLabourMinutes,
    IReadOnlyList<LabourRecord> Labour,
    IReadOnlyList<MaterialRecord> Materials,
    IReadOnlyList<NoteRecord> Notes,
    IReadOnlyList<PhotoRecord> Photos);

/// <summary>
/// An appointment for the work order: the current scheduled one, or an earlier one that was cancelled or completed (with
/// its outcome: the job completed, or another visit needed and why).
/// </summary>
public sealed record AppointmentResult(
    Guid Id,
    Guid TechnicianId,
    string TechnicianName,
    DateTime StartUtc,
    DateTime EndUtc,
    int DurationMinutes,
    AppointmentStatus Status,
    DateTime CreatedAtUtc,
    Guid CreatedByUserId,
    string CreatedByName,
    DateTime? CancelledAtUtc,
    Guid? CancelledByUserId,
    string? CancelledByName,
    string? CancellationReason,
    AppointmentOutcome? Outcome,
    string? OutcomeReason,
    DateTime? CompletedAtUtc,
    Guid? CompletedByUserId,
    string? CompletedByName);

/// <summary>One status history entry, oldest first. FromStatus is null for the entry made when the work order was created.</summary>
public sealed record WorkOrderStatusChangeResult(
    WorkOrderStatus? FromStatus,
    WorkOrderStatus ToStatus,
    DateTime ChangedAtUtc,
    Guid ChangedByUserId,
    string ChangedByName,
    string? Note);
