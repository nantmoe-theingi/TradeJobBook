using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.Trades;

namespace TradeJobbook.Domain.WorkOrders;

/// <summary>
/// The job to be done, created from a reviewed service request. Starts as Draft; scheduling an appointment makes it
/// Scheduled. Every status change is kept in <see cref="StatusHistory"/>. The original request is never changed.
/// </summary>
public sealed class WorkOrder
{
    public const int ReferenceNumberMaxLength = 50;
    public const int TitleMaxLength = ServiceRequest.TitleMaxLength;
    public const int DescriptionMaxLength = ServiceRequest.DescriptionMaxLength;

    private readonly List<WorkOrderStatusChange> _statusHistory = new();

    public Guid Id { get; private set; }
    public string ReferenceNumber { get; private set; } = null!;
    public Guid ServiceRequestId { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid PropertyId { get; private set; }
    public Guid TradeTypeId { get; private set; }
    public Guid ServiceCategoryId { get; private set; }
    public string Title { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public ServiceRequestPriority Priority { get; private set; }
    public int EstimatedDurationMinutes { get; private set; }
    public WorkOrderStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public Guid CreatedByUserId { get; private set; }

    public IReadOnlyCollection<WorkOrderStatusChange> StatusHistory => _statusHistory.AsReadOnly();

    // Required by Entity Framework Core when loading from the database.
    private WorkOrder()
    {
    }

    /// <summary>
    /// Converts a reviewed request into a Draft work order and marks the request Converted. The job details may be
    /// corrected here; they are stored on the work order only. Everything is validated before anything changes.
    /// </summary>
    public static WorkOrder ConvertFrom(
        ServiceRequest request,
        string referenceNumber,
        TradeType tradeType,
        ServiceCategory serviceCategory,
        ServiceRequestPriority priority,
        string title,
        string description,
        int estimatedDurationMinutes,
        Guid convertedByUserId,
        DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.EnsureCanBeConverted();
        ServiceCategorySelection.EnsureSelectable(tradeType, serviceCategory);

        var workOrder = new WorkOrder
        {
            Id = Guid.NewGuid(),
            ReferenceNumber = Guard.Required(referenceNumber, ReferenceNumberMaxLength, "Reference number"),
            ServiceRequestId = request.Id,
            CustomerId = request.CustomerId,
            PropertyId = request.PropertyId,
            TradeTypeId = tradeType.Id,
            ServiceCategoryId = serviceCategory.Id,
            Title = Guard.Required(title, TitleMaxLength, "Title"),
            Description = Guard.Required(description, DescriptionMaxLength, "Description"),
            Priority = Guard.DefinedEnum(priority, "Priority"),
            EstimatedDurationMinutes = SchedulingRules.EnsureValidDuration(estimatedDurationMinutes, "Estimated duration"),
            Status = WorkOrderStatus.Draft,
            CreatedByUserId = Guard.NotEmpty(convertedByUserId, "Converted by"),
            CreatedAtUtc = Guard.Utc(utcNow, "Created date")
        };

        workOrder._statusHistory.Add(WorkOrderStatusChange.Create(
            workOrder.Id, fromStatus: null, WorkOrderStatus.Draft, convertedByUserId, note: null, utcNow));

        request.MarkConverted(convertedByUserId, utcNow);

        return workOrder;
    }

    /// <summary>
    /// Changes the job details of a Draft work order. Returns the names of the fields that changed (for the audit
    /// record); an empty list means nothing changed.
    /// </summary>
    public IReadOnlyList<string> Edit(
        TradeType tradeType,
        ServiceCategory serviceCategory,
        ServiceRequestPriority priority,
        string title,
        string description,
        int estimatedDurationMinutes)
    {
        if (Status != WorkOrderStatus.Draft)
        {
            throw new DomainException(
                "Only a draft work order can be edited. Cancel the appointment first, then edit and reschedule.");
        }

        ServiceCategorySelection.EnsureSelectable(tradeType, serviceCategory);
        var newTitle = Guard.Required(title, TitleMaxLength, "Title");
        var newDescription = Guard.Required(description, DescriptionMaxLength, "Description");
        var newPriority = Guard.DefinedEnum(priority, "Priority");
        var newDuration = SchedulingRules.EnsureValidDuration(estimatedDurationMinutes, "Estimated duration");

        var changedFields = new List<string>();

        if (TradeTypeId != tradeType.Id) changedFields.Add("TradeType");
        if (ServiceCategoryId != serviceCategory.Id) changedFields.Add("ServiceCategory");
        if (Priority != newPriority) changedFields.Add("Priority");
        if (Title != newTitle) changedFields.Add("Title");
        if (Description != newDescription) changedFields.Add("Description");
        if (EstimatedDurationMinutes != newDuration) changedFields.Add("EstimatedDuration");

        TradeTypeId = tradeType.Id;
        ServiceCategoryId = serviceCategory.Id;
        Priority = newPriority;
        Title = newTitle;
        Description = newDescription;
        EstimatedDurationMinutes = newDuration;

        return changedFields;
    }

    /// <summary>Draft → Scheduled, when an appointment is booked.</summary>
    public void MarkScheduled(Guid changedByUserId, DateTime utcNow) =>
        ChangeStatus(WorkOrderStatus.Draft, WorkOrderStatus.Scheduled, changedByUserId, note: null, utcNow);

    /// <summary>Scheduled → Draft, when the appointment is cancelled.</summary>
    public void ReturnToDraft(Guid changedByUserId, string? note, DateTime utcNow) =>
        ChangeStatus(WorkOrderStatus.Scheduled, WorkOrderStatus.Draft, changedByUserId, note, utcNow);

    private void ChangeStatus(WorkOrderStatus from, WorkOrderStatus to, Guid changedByUserId, string? note, DateTime utcNow)
    {
        if (Status != from)
        {
            throw new DomainException($"The work order must be {from} to become {to}; it is {Status}.");
        }

        // Created (and so validated) before the status changes.
        var change = WorkOrderStatusChange.Create(Id, from, to, changedByUserId, note, utcNow);

        _statusHistory.Add(change);
        Status = to;
    }
}
