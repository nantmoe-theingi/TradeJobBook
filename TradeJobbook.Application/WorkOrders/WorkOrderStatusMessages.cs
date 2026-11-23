using TradeJobbook.Domain.WorkOrders;

namespace TradeJobbook.Application.WorkOrders;

/// <summary>Why the office can't do something to a work order in its current status (409 messages).</summary>
public static class WorkOrderStatusMessages
{
    public const string InProgress =
        "This job is in progress, so its appointment can't be changed. The technician can mark it as needing another visit.";

    public const string Completed = "This job is completed and can't be changed.";

    public const string OnHoldNoVisit = "This work order is on hold with no scheduled visit. Schedule another visit instead.";

    public const string AlreadyScheduled = "This work order already has a scheduled appointment. Reschedule it instead.";

    /// <summary>Why a work order in this status can't be edited (only Draft can be).</summary>
    public static string CantEdit(WorkOrderStatus status) => status switch
    {
        WorkOrderStatus.Scheduled => "This work order is scheduled. Cancel the appointment first, then edit and reschedule.",
        WorkOrderStatus.InProgress => "This job is in progress, so its details can't be edited.",
        WorkOrderStatus.OnHold => "This job is on hold after a visit, so its details can't be edited. Schedule another visit instead.",
        WorkOrderStatus.Completed => Completed,
        _ => $"A work order can't be edited while it is {status}."
    };

    /// <summary>Why the work order can't be scheduled (only Draft and On hold can be).</summary>
    public static string CantSchedule(WorkOrderStatus status) => status switch
    {
        WorkOrderStatus.Scheduled => AlreadyScheduled,
        WorkOrderStatus.InProgress => InProgress,
        WorkOrderStatus.Completed => Completed,
        _ => $"A work order can't be scheduled while it is {status}."
    };

    /// <summary>Why the work order's appointment can't be rescheduled or cancelled (only a Scheduled one can be).</summary>
    public static string NoAppointmentToChange(WorkOrderStatus status, string whenDraft) => status switch
    {
        WorkOrderStatus.InProgress => InProgress,
        WorkOrderStatus.Completed => Completed,
        WorkOrderStatus.OnHold => OnHoldNoVisit,
        _ => whenDraft
    };
}
