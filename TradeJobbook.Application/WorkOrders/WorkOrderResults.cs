using TradeJobbook.Application.Common;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.WorkOrders;

namespace TradeJobbook.Application.WorkOrders;

/// <summary>One row of the work order list.</summary>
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
    DateTime CreatedAtUtc);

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
    IReadOnlyList<AppointmentResult> CancelledAppointments);

/// <summary>An appointment for the work order: the current scheduled one, or an earlier one that was cancelled.</summary>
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
    string? CancellationReason);

/// <summary>One status history entry, oldest first. FromStatus is null for the entry made when the work order was created.</summary>
public sealed record WorkOrderStatusChangeResult(
    WorkOrderStatus? FromStatus,
    WorkOrderStatus ToStatus,
    DateTime ChangedAtUtc,
    Guid ChangedByUserId,
    string ChangedByName,
    string? Note);
