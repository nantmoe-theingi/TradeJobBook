using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.Trades;

namespace TradeJobbook.Domain.WorkOrders;

/// <summary>
/// The job to be done, created from a reviewed service request. Starts as Draft; scheduling an appointment makes it
/// Scheduled. The assigned technician starts it (InProgress), records labour, materials, notes and photos, and completes
/// it, or marks it as needing another visit (OnHold) until the office schedules the next visit. Every status change is
/// kept in <see cref="StatusHistory"/>. The original request is never changed, and a completed work order's job and
/// work records are final; only its costing (customer charge, material unit costs and other costs) can still be entered.
/// </summary>
/// <remarks>
/// Which technician may act (the one on the current visit) is checked by the Application layer, which passes in the
/// visit's appointment; these methods check that it is this work order's scheduled appointment.
/// </remarks>
public sealed class WorkOrder
{
    public const int ReferenceNumberMaxLength = 50;
    public const int TitleMaxLength = ServiceRequest.TitleMaxLength;
    public const int DescriptionMaxLength = ServiceRequest.DescriptionMaxLength;
    public const int CompletionSummaryMaxLength = 4000;
    public const int NeedsAnotherVisitReasonMaxLength = WorkOrderStatusChange.NoteMaxLength;
    public const int MaxAttachments = 20;
    public const int MaxCosts = 50;

    private readonly List<WorkOrderStatusChange> _statusHistory = new();
    private readonly List<LabourEntry> _labourEntries = new();
    private readonly List<MaterialUsage> _materialUsages = new();
    private readonly List<JobNote> _notes = new();
    private readonly List<JobAttachment> _attachments = new();
    private readonly List<JobCost> _costs = new();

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

    /// <summary>When the job was first started; null until then (a no-access visit doesn't start it).</summary>
    public DateTime? StartedAtUtc { get; private set; }
    public Guid? StartedByUserId { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public Guid? CompletedByUserId { get; private set; }

    /// <summary>What was done; required to complete.</summary>
    public string? CompletionSummary { get; private set; }

    /// <summary>
    /// Visits that ended with "needs another visit". Cancelling a later visit returns the work order to OnHold rather
    /// than Draft, because work has already happened.
    /// </summary>
    public int CompletedVisitCount { get; private set; }

    /// <summary>
    /// What the customer is charged, in NZD excluding GST (Scenario 4); null until the office enters it. Stands in for
    /// invoicing until that is built.
    /// </summary>
    public decimal? CustomerCharge { get; private set; }

    public Guid? CustomerChargeSetByUserId { get; private set; }
    public DateTime? CustomerChargeSetAtUtc { get; private set; }

    public IReadOnlyCollection<WorkOrderStatusChange> StatusHistory => _statusHistory.AsReadOnly();
    public IReadOnlyCollection<LabourEntry> LabourEntries => _labourEntries.AsReadOnly();
    public IReadOnlyCollection<MaterialUsage> MaterialUsages => _materialUsages.AsReadOnly();

    /// <summary>Append-only: notes are never changed or removed.</summary>
    public IReadOnlyCollection<JobNote> Notes => _notes.AsReadOnly();

    public IReadOnlyCollection<JobAttachment> Attachments => _attachments.AsReadOnly();

    /// <summary>Travel and other costs entered by the office once the job is completed (Scenario 4).</summary>
    public IReadOnlyCollection<JobCost> Costs => _costs.AsReadOnly();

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
            throw new DomainException("Only a draft work order can be edited.");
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

    /// <summary>Draft → Scheduled (first visit) or OnHold → Scheduled (another visit), when an appointment is booked.</summary>
    public void MarkScheduled(Guid changedByUserId, DateTime utcNow) =>
        ChangeStatus([WorkOrderStatus.Draft, WorkOrderStatus.OnHold], WorkOrderStatus.Scheduled, changedByUserId, note: null, utcNow);

    /// <summary>
    /// When the scheduled appointment is cancelled: back to Draft for a first visit, or to OnHold if there has been an
    /// earlier visit (so a part-done job never becomes editable again).
    /// </summary>
    public void ReturnToUnscheduled(Guid changedByUserId, string? note, DateTime utcNow) =>
        ChangeStatus(
            [WorkOrderStatus.Scheduled],
            CompletedVisitCount > 0 ? WorkOrderStatus.OnHold : WorkOrderStatus.Draft,
            changedByUserId, note, utcNow);

    /// <summary>Scheduled → InProgress: the technician starts the job, at or after the appointment's start time.</summary>
    public void Start(Appointment appointment, Guid startedByUserId, DateTime utcNow)
    {
        EnsureStatus("start the job", WorkOrderStatus.Scheduled);
        EnsureCurrentVisit(appointment);
        EnsureVisitHasStarted(appointment, utcNow);

        ChangeStatus([WorkOrderStatus.Scheduled], WorkOrderStatus.InProgress, startedByUserId, note: null, utcNow);

        if (StartedAtUtc is null)
        {
            StartedAtUtc = utcNow;
            StartedByUserId = startedByUserId;
        }
    }

    /// <summary>
    /// Scheduled or InProgress → OnHold: the job needs another visit (for example no access, or a part on order). Allowed
    /// at or after the appointment's start time; the reason is required. The appointment is completed with that outcome.
    /// </summary>
    public void MarkNeedsAnotherVisit(Appointment appointment, Guid changedByUserId, string reason, DateTime utcNow)
    {
        EnsureStatus("mark the job as needing another visit", WorkOrderStatus.Scheduled, WorkOrderStatus.InProgress);
        EnsureCurrentVisit(appointment);
        EnsureVisitHasStarted(appointment, utcNow);
        var validReason = Guard.Required(reason, NeedsAnotherVisitReasonMaxLength, "Reason");
        Guard.NotEmpty(changedByUserId, "Changed by");

        appointment.MarkNeedsAnotherVisit(changedByUserId, validReason, utcNow);
        ChangeStatus([Status], WorkOrderStatus.OnHold, changedByUserId, validReason, utcNow);
        CompletedVisitCount++;
    }

    /// <summary>
    /// InProgress → Completed: needs a summary and at least one labour entry from any visit. The appointment is completed
    /// too. A completed work order is final: nothing more can be recorded or changed.
    /// </summary>
    public void Complete(Appointment appointment, Guid completedByUserId, string summary, DateTime utcNow)
    {
        EnsureStatus("complete the job", WorkOrderStatus.InProgress);
        EnsureCurrentVisit(appointment);
        var validSummary = Guard.Required(summary, CompletionSummaryMaxLength, "Completion summary");
        Guard.NotEmpty(completedByUserId, "Completed by");

        if (_labourEntries.Count == 0)
        {
            throw new DomainException("Record at least one labour entry before completing the job.");
        }

        appointment.Complete(completedByUserId, utcNow);
        ChangeStatus([WorkOrderStatus.InProgress], WorkOrderStatus.Completed, completedByUserId, note: null, utcNow);
        CompletionSummary = validSummary;
        CompletedAtUtc = utcNow;
        CompletedByUserId = completedByUserId;
    }

    // ---- Work records: added during the current visit while the job is in progress -------------------------------

    public LabourEntry AddLabour(
        Appointment appointment, Guid recordedByUserId, DateTime startUtc, DateTime endUtc, string? note, DateTime utcNow)
    {
        EnsureRecording(appointment);
        var entry = LabourEntry.Create(Id, appointment.Id, appointment.TechnicianId, startUtc, endUtc, note, recordedByUserId, utcNow);
        _labourEntries.Add(entry);
        return entry;
    }

    /// <summary>Changes one of the person's own labour entries. Returns null if there is no such entry.</summary>
    public LabourEntryChange? ChangeLabour(
        Guid labourEntryId, Guid changedByUserId, DateTime startUtc, DateTime endUtc, string? note, DateTime utcNow)
    {
        EnsureStatus("change labour", WorkOrderStatus.InProgress);
        var entry = FindOwn(_labourEntries, labourEntryId, changedByUserId, e => e.Id, e => e.CreatedByUserId);
        return entry?.Change(startUtc, endUtc, note, utcNow);
    }

    /// <summary>Deletes one of the person's own labour entries. Returns the deleted entry, or null if there is no such entry.</summary>
    public LabourEntry? DeleteLabour(Guid labourEntryId, Guid deletedByUserId)
    {
        EnsureStatus("delete labour", WorkOrderStatus.InProgress);
        var entry = FindOwn(_labourEntries, labourEntryId, deletedByUserId, e => e.Id, e => e.CreatedByUserId);
        if (entry is not null) _labourEntries.Remove(entry);
        return entry;
    }

    public MaterialUsage AddMaterial(
        Appointment appointment, Guid recordedByUserId, string description, decimal quantity, string unit, DateTime utcNow)
    {
        EnsureRecording(appointment);
        var usage = MaterialUsage.Create(Id, appointment.Id, description, quantity, unit, recordedByUserId, utcNow);
        _materialUsages.Add(usage);
        return usage;
    }

    /// <summary>Changes one of the person's own material usages. Returns null if there is no such usage.</summary>
    public MaterialUsageChange? ChangeMaterial(Guid materialUsageId, Guid changedByUserId, string description, decimal quantity, string unit)
    {
        EnsureStatus("change materials", WorkOrderStatus.InProgress);
        var usage = FindOwn(_materialUsages, materialUsageId, changedByUserId, m => m.Id, m => m.CreatedByUserId);
        return usage?.Change(description, quantity, unit);
    }

    /// <summary>Deletes one of the person's own material usages. Returns the deleted usage, or null if there is no such usage.</summary>
    public MaterialUsage? DeleteMaterial(Guid materialUsageId, Guid deletedByUserId)
    {
        EnsureStatus("delete materials", WorkOrderStatus.InProgress);
        var usage = FindOwn(_materialUsages, materialUsageId, deletedByUserId, m => m.Id, m => m.CreatedByUserId);
        if (usage is not null) _materialUsages.Remove(usage);
        return usage;
    }

    /// <summary>Adds a note. Notes are append-only: there is no way to change or delete one.</summary>
    public JobNote AddNote(Appointment appointment, Guid recordedByUserId, string text, DateTime utcNow)
    {
        EnsureRecording(appointment);
        var note = JobNote.Create(Id, appointment.Id, text, recordedByUserId, utcNow);
        _notes.Add(note);
        return note;
    }

    /// <summary>Adds a photo's details (the file is already stored). At most 20 photos per work order.</summary>
    public JobAttachment AddAttachment(
        Appointment appointment, Guid addedByUserId, string originalFileName, string storagePath, string contentType,
        long fileSizeBytes, string? caption, DateTime utcNow)
    {
        EnsureRecording(appointment);

        if (_attachments.Count >= MaxAttachments)
        {
            throw new DomainException($"A work order can have at most {MaxAttachments} photos.");
        }

        var attachment = JobAttachment.Create(
            Id, appointment.Id, originalFileName, storagePath, contentType, fileSizeBytes, caption, addedByUserId, utcNow);
        _attachments.Add(attachment);
        return attachment;
    }

    /// <summary>Changes the caption of one of the person's own photos. Returns whether it changed, or null if there is no such photo.</summary>
    public bool? ChangeAttachmentCaption(Guid attachmentId, Guid changedByUserId, string? caption)
    {
        EnsureStatus("change a photo", WorkOrderStatus.InProgress);
        var attachment = FindOwn(_attachments, attachmentId, changedByUserId, a => a.Id, a => a.CreatedByUserId);
        return attachment?.ChangeCaption(caption);
    }

    /// <summary>
    /// Removes one of the person's own photos; the caller then deletes the stored file. Returns the removed photo, or
    /// null if there is no such photo.
    /// </summary>
    public JobAttachment? DeleteAttachment(Guid attachmentId, Guid deletedByUserId)
    {
        EnsureStatus("delete a photo", WorkOrderStatus.InProgress);
        var attachment = FindOwn(_attachments, attachmentId, deletedByUserId, a => a.Id, a => a.CreatedByUserId);
        if (attachment is not null) _attachments.Remove(attachment);
        return attachment;
    }

    // ---- Costing (Scenario 4): entered by the office once the job is completed ---------------------------------
    // Costing is a financial record kept alongside the work records. The work records stay read-only after completion;
    // costing stays editable, and the Application layer audits every change.

    /// <summary>Sets the customer charge. Returns the old and new charge (for the audit record); who and when change only if it changed.</summary>
    public AmountChange SetCustomerCharge(decimal amount, Guid setByUserId, DateTime utcNow)
    {
        EnsureCosting();

        var newCharge = Money.Amount(amount, "Customer charge");
        var setBy = Guard.NotEmpty(setByUserId, "Set by");
        var setAt = Guard.Utc(utcNow, nameof(utcNow));

        var change = new AmountChange(CustomerCharge, newCharge);

        if (change.HasChanged)
        {
            CustomerCharge = newCharge;
            CustomerChargeSetByUserId = setBy;
            CustomerChargeSetAtUtc = setAt;
        }

        return change;
    }

    /// <summary>Sets a material line's unit cost. Returns the old and new cost, or null if there is no such line.</summary>
    public AmountChange? SetMaterialUnitCost(Guid materialUsageId, decimal unitCost, Guid setByUserId, DateTime utcNow)
    {
        EnsureCosting();
        var usage = _materialUsages.SingleOrDefault(m => m.Id == materialUsageId);
        return usage?.SetUnitCost(unitCost, setByUserId, utcNow);
    }

    /// <summary>Adds a travel or other cost. At most 50 per work order.</summary>
    public JobCost AddCost(JobCostType type, string description, decimal amount, Guid addedByUserId, DateTime utcNow)
    {
        EnsureCosting();

        if (_costs.Count >= MaxCosts)
        {
            throw new DomainException($"A work order can have at most {MaxCosts} cost lines.");
        }

        var cost = JobCost.Create(Id, type, description, amount, addedByUserId, utcNow);
        _costs.Add(cost);
        return cost;
    }

    /// <summary>Changes a travel or other cost. Returns what changed, or null if there is no such cost.</summary>
    public JobCostChange? ChangeCost(
        Guid costId, JobCostType type, string description, decimal amount, Guid changedByUserId, DateTime utcNow)
    {
        EnsureCosting();
        var cost = _costs.SingleOrDefault(c => c.Id == costId);
        return cost?.Change(type, description, amount, changedByUserId, utcNow);
    }

    /// <summary>Deletes a travel or other cost. Returns the deleted cost, or null if there is no such cost.</summary>
    public JobCost? DeleteCost(Guid costId)
    {
        EnsureCosting();
        var cost = _costs.SingleOrDefault(c => c.Id == costId);
        if (cost is not null) _costs.Remove(cost);
        return cost;
    }

    // ---- Rules shared by the methods above ---------------------------------------------------------------------

    private void EnsureCosting()
    {
        if (Status != WorkOrderStatus.Completed)
        {
            throw new DomainException("Charges and costs can only be entered once the job is completed.");
        }
    }

    private void EnsureStatus(string action, params WorkOrderStatus[] allowed)
    {
        if (!allowed.Contains(Status))
        {
            throw new DomainException(Status == WorkOrderStatus.Completed
                ? "This job is completed and can't be changed."
                : $"You can't {action} while the work order is {Status}.");
        }
    }

    /// <summary>The appointment must be this work order's scheduled (current) visit.</summary>
    private void EnsureCurrentVisit(Appointment appointment)
    {
        ArgumentNullException.ThrowIfNull(appointment);

        if (appointment.WorkOrderId != Id || appointment.Status != AppointmentStatus.Scheduled)
        {
            throw new DomainException("This visit is no longer scheduled.");
        }
    }

    private static void EnsureVisitHasStarted(Appointment appointment, DateTime utcNow)
    {
        if (!appointment.HasStarted(utcNow))
        {
            throw new DomainException("This can only be done at or after the appointment's start time.");
        }
    }

    private void EnsureRecording(Appointment appointment)
    {
        if (Status != WorkOrderStatus.InProgress)
        {
            throw new DomainException(Status == WorkOrderStatus.Completed
                ? "This job is completed and can't be changed."
                : "Work can only be recorded while the job is in progress.");
        }

        EnsureCurrentVisit(appointment);
    }

    /// <summary>Finds a record; null if it doesn't exist. Throws if it belongs to someone else (they can't change it).</summary>
    private static T? FindOwn<T>(List<T> records, Guid id, Guid userId, Func<T, Guid> idOf, Func<T, Guid> ownerOf) where T : class
    {
        var record = records.SingleOrDefault(r => idOf(r) == id);

        if (record is not null && ownerOf(record) != userId)
        {
            throw new DomainException("You can only change or delete what you recorded yourself.");
        }

        return record;
    }

    private void ChangeStatus(WorkOrderStatus[] from, WorkOrderStatus to, Guid changedByUserId, string? note, DateTime utcNow)
    {
        if (!from.Contains(Status))
        {
            throw new DomainException($"The work order can't become {to} while it is {Status}.");
        }

        // Created (and so validated) before the status changes.
        var change = WorkOrderStatusChange.Create(Id, Status, to, changedByUserId, note, utcNow);

        _statusHistory.Add(change);
        Status = to;
    }
}
