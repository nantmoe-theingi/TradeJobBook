using Microsoft.Extensions.Logging;
using TradeJobbook.Application.Audit;
using TradeJobbook.Application.Common;
using TradeJobbook.Application.Scheduling;
using TradeJobbook.Application.ServiceRequests;
using TradeJobbook.Application.Technicians;
using TradeJobbook.Domain.Audit;
using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.WorkOrders;

namespace TradeJobbook.Application.WorkOrders;

/// <summary>
/// Scenario 3: the technician on the current visit starts the job, records labour, materials and notes, and completes
/// it, or marks it as needing another visit. Only that technician can act; the rules themselves live in WorkOrder.
/// </summary>
/// <remarks>
/// Each action runs in one transaction that locks the work order's row first and then reloads the appointment, so a
/// reschedule or a second action by the same technician can't interleave. The results:
/// <list type="bullet">
/// <item>someone else's appointment, or an unknown one: <see cref="NotFoundException"/> (its existence isn't revealed);</item>
/// <item>a visit that is no longer current, an action the job's status doesn't allow, an action before the
/// appointment's start time, or someone else's record: <see cref="ConflictException"/>;</item>
/// <item>invalid values: DomainException, from the domain.</item>
/// </list>
/// Changes and deletions of labour, materials and photos are audited in the same transaction; additions and notes are
/// not. Photo files are stored only once every check has passed, and are removed again if saving fails; a deleted
/// photo's file is removed after the deletion is committed.
/// </remarks>
public sealed class JobWorkService
{
    private const string NotCurrentMessage = "This visit is no longer scheduled. Reload your jobs.";
    private const string CompletedMessage = "This job is completed and can't be changed.";
    private const string NotStartedMessage = "This can only be done at or after the appointment's start time.";
    private const string NotOwnMessage = "You can only change or delete what you recorded yourself.";

    private readonly ITechnicianRepository _technicianRepository;
    private readonly IAppointmentRepository _appointmentRepository;
    private readonly IWorkOrderRepository _workOrderRepository;
    private readonly IAuditLog _auditLog;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFileStorage _fileStorage;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<JobWorkService> _logger;

    public JobWorkService(
        ITechnicianRepository technicianRepository,
        IAppointmentRepository appointmentRepository,
        IWorkOrderRepository workOrderRepository,
        IAuditLog auditLog,
        IUnitOfWork unitOfWork,
        IFileStorage fileStorage,
        TimeProvider timeProvider,
        ILogger<JobWorkService> logger)
    {
        _technicianRepository = technicianRepository;
        _appointmentRepository = appointmentRepository;
        _workOrderRepository = workOrderRepository;
        _auditLog = auditLog;
        _unitOfWork = unitOfWork;
        _fileStorage = fileStorage;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>Scheduled → In progress, at or after the appointment's start time.</summary>
    public Task StartAsync(Guid userId, Guid appointmentId, CancellationToken ct) =>
        RunAsync(userId, appointmentId, ct, job =>
        {
            Require(job.WorkOrder.Status == WorkOrderStatus.Scheduled,
                job.WorkOrder.Status == WorkOrderStatus.InProgress ? "This job has already been started." : StatusMessage(job.WorkOrder));
            Require(job.Appointment.HasStarted(job.UtcNow), NotStartedMessage);

            job.WorkOrder.Start(job.Appointment, userId, job.UtcNow);
        });

    /// <summary>
    /// Scheduled or In progress → On hold, at or after the appointment's start time, with a reason. Completes the visit.
    /// </summary>
    public Task MarkNeedsAnotherVisitAsync(Guid userId, Guid appointmentId, string? reason, CancellationToken ct) =>
        RunAsync(userId, appointmentId, ct, job =>
        {
            Require(job.WorkOrder.Status is WorkOrderStatus.Scheduled or WorkOrderStatus.InProgress, StatusMessage(job.WorkOrder));
            Require(job.Appointment.HasStarted(job.UtcNow), NotStartedMessage);

            job.WorkOrder.MarkNeedsAnotherVisit(job.Appointment, userId, reason ?? string.Empty, job.UtcNow);
        });

    /// <summary>In progress → Completed, with a summary; needs at least one labour entry from any visit.</summary>
    public Task CompleteAsync(Guid userId, Guid appointmentId, string? summary, CancellationToken ct) =>
        RunAsync(userId, appointmentId, ct, job =>
        {
            Require(job.WorkOrder.Status == WorkOrderStatus.InProgress,
                job.WorkOrder.Status == WorkOrderStatus.Scheduled ? "Start the job before completing it." : StatusMessage(job.WorkOrder));

            job.WorkOrder.Complete(job.Appointment, userId, summary ?? string.Empty, job.UtcNow);
        });

    public Task AddLabourAsync(Guid userId, Guid appointmentId, LabourInput input, CancellationToken ct) =>
        RunAsync(userId, appointmentId, ct, job =>
        {
            RequireRecording(job.WorkOrder);
            job.WorkOrder.AddLabour(job.Appointment, userId, input.StartUtc, input.EndUtc, input.Note, job.UtcNow);
        });

    public Task ChangeLabourAsync(Guid userId, Guid appointmentId, Guid labourEntryId, LabourInput input, CancellationToken ct) =>
        RunAsync(userId, appointmentId, ct, job =>
        {
            RequireRecording(job.WorkOrder);
            RequireOwn(job.WorkOrder.LabourEntries, labourEntryId, userId, e => e.Id, e => e.CreatedByUserId, nameof(LabourEntry));

            var change = job.WorkOrder.ChangeLabour(labourEntryId, userId, input.StartUtc, input.EndUtc, input.Note, job.UtcNow)!;
            if (change.HasChanges)
            {
                Audit(job, AuditAction.LabourEntryChanged, AuditDetails.LabourEntryChanged(labourEntryId, change));
            }
        });

    public Task DeleteLabourAsync(Guid userId, Guid appointmentId, Guid labourEntryId, CancellationToken ct) =>
        RunAsync(userId, appointmentId, ct, job =>
        {
            RequireRecording(job.WorkOrder);
            RequireOwn(job.WorkOrder.LabourEntries, labourEntryId, userId, e => e.Id, e => e.CreatedByUserId, nameof(LabourEntry));

            var deleted = job.WorkOrder.DeleteLabour(labourEntryId, userId)!;
            Audit(job, AuditAction.LabourEntryDeleted, AuditDetails.LabourEntryDeleted(deleted));
        });

    public Task AddMaterialAsync(Guid userId, Guid appointmentId, MaterialInput input, CancellationToken ct) =>
        RunAsync(userId, appointmentId, ct, job =>
        {
            RequireRecording(job.WorkOrder);
            job.WorkOrder.AddMaterial(job.Appointment, userId, input.Description, input.Quantity, input.Unit, job.UtcNow);
        });

    public Task ChangeMaterialAsync(Guid userId, Guid appointmentId, Guid materialUsageId, MaterialInput input, CancellationToken ct) =>
        RunAsync(userId, appointmentId, ct, job =>
        {
            RequireRecording(job.WorkOrder);
            RequireOwn(job.WorkOrder.MaterialUsages, materialUsageId, userId, m => m.Id, m => m.CreatedByUserId, nameof(MaterialUsage));

            var change = job.WorkOrder.ChangeMaterial(materialUsageId, userId, input.Description, input.Quantity, input.Unit)!;
            if (change.HasChanges)
            {
                Audit(job, AuditAction.MaterialUsageChanged, AuditDetails.MaterialUsageChanged(materialUsageId, change));
            }
        });

    public Task DeleteMaterialAsync(Guid userId, Guid appointmentId, Guid materialUsageId, CancellationToken ct) =>
        RunAsync(userId, appointmentId, ct, job =>
        {
            RequireRecording(job.WorkOrder);
            RequireOwn(job.WorkOrder.MaterialUsages, materialUsageId, userId, m => m.Id, m => m.CreatedByUserId, nameof(MaterialUsage));

            var deleted = job.WorkOrder.DeleteMaterial(materialUsageId, userId)!;
            Audit(job, AuditAction.MaterialUsageDeleted, AuditDetails.MaterialUsageDeleted(deleted));
        });

    /// <summary>Adds a note. Notes are append-only: a correction is a new note.</summary>
    public Task AddNoteAsync(Guid userId, Guid appointmentId, string? text, CancellationToken ct) =>
        RunAsync(userId, appointmentId, ct, job =>
        {
            RequireRecording(job.WorkOrder);
            job.WorkOrder.AddNote(job.Appointment, userId, text ?? string.Empty, job.UtcNow);
        });

    /// <summary>
    /// Adds photos (already checked for type, size and content by the caller), each with the same optional caption. At
    /// most 20 per work order: an upload that would go over is refused before any file is stored.
    /// </summary>
    public async Task AddPhotosAsync(
        Guid userId, Guid appointmentId, IReadOnlyList<AttachmentInput> photos, string? caption, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(photos);
        var savedPaths = new List<string>();

        try
        {
            await RunAsync(userId, appointmentId, ct, async job =>
            {
                RequireRecording(job.WorkOrder);

                if (photos.Count == 0)
                {
                    throw new DomainException("Choose at least one photo.");
                }

                if (job.WorkOrder.Attachments.Count + photos.Count > WorkOrder.MaxAttachments)
                {
                    var remaining = WorkOrder.MaxAttachments - job.WorkOrder.Attachments.Count;
                    throw new DomainException(
                        $"A work order can have at most {WorkOrder.MaxAttachments} photos; {remaining} more can be added.");
                }

                foreach (var photo in photos)
                {
                    var storagePath = await _fileStorage.SaveAsync(photo.Content, photo.FileName, photo.ContentType, ct);
                    savedPaths.Add(storagePath);

                    job.WorkOrder.AddAttachment(
                        job.Appointment, userId, photo.FileName, storagePath, photo.ContentType, photo.FileSizeBytes, caption, job.UtcNow);
                }
            });
        }
        catch
        {
            await DeleteFilesAsync(savedPaths);
            throw;
        }
    }

    /// <summary>Changes the caption of one of the technician's own photos (blank removes it).</summary>
    public Task ChangePhotoCaptionAsync(Guid userId, Guid appointmentId, Guid attachmentId, string? caption, CancellationToken ct) =>
        RunAsync(userId, appointmentId, ct, job =>
        {
            RequireRecording(job.WorkOrder);
            RequireOwn(job.WorkOrder.Attachments, attachmentId, userId, a => a.Id, a => a.CreatedByUserId, nameof(JobAttachment));

            if (job.WorkOrder.ChangeAttachmentCaption(attachmentId, userId, caption) == true)
            {
                Audit(job, AuditAction.JobAttachmentChanged, AuditDetails.JobAttachmentChanged(attachmentId, ["Caption"]));
            }
        });

    /// <summary>Deletes one of the technician's own photos; the stored file is removed once the deletion is saved.</summary>
    public async Task DeletePhotoAsync(Guid userId, Guid appointmentId, Guid attachmentId, CancellationToken ct)
    {
        string? storagePath = null;

        await RunAsync(userId, appointmentId, ct, job =>
        {
            RequireRecording(job.WorkOrder);
            RequireOwn(job.WorkOrder.Attachments, attachmentId, userId, a => a.Id, a => a.CreatedByUserId, nameof(JobAttachment));

            var deleted = job.WorkOrder.DeleteAttachment(attachmentId, userId)!;
            storagePath = deleted.StoragePath;
            Audit(job, AuditAction.JobAttachmentDeleted, AuditDetails.JobAttachmentDeleted(deleted));
        });

        await DeleteFilesAsync([storagePath!]);
    }

    private sealed record JobContext(WorkOrder WorkOrder, Appointment Appointment, Guid UserId, DateTime UtcNow);

    /// <summary>
    /// Checks the appointment is the signed-in technician's, locks its work order, reloads the appointment, checks it is
    /// still the current visit, runs the action and saves everything (with any audit event) together.
    /// </summary>
    private Task RunAsync(Guid userId, Guid appointmentId, CancellationToken ct, Action<JobContext> action) =>
        RunAsync(userId, appointmentId, ct, job =>
        {
            action(job);
            return Task.CompletedTask;
        });

    private async Task RunAsync(Guid userId, Guid appointmentId, CancellationToken ct, Func<JobContext, Task> action)
    {
        var technicianId = await _technicianRepository.GetIdByUserIdAsync(userId, ct);
        var ownership = await _appointmentRepository.GetOwnershipAsync(appointmentId, ct);

        if (technicianId is null || ownership is null || ownership.TechnicianId != technicianId)
        {
            throw new NotFoundException(nameof(Appointment), appointmentId);
        }

        await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);

        var workOrder = await _workOrderRepository.GetWithRecordsForUpdateAsync(ownership.WorkOrderId, ct)
            ?? throw new NotFoundException(nameof(Appointment), appointmentId);
        var appointment = await _appointmentRepository.GetForChangeAsync(appointmentId, ct)
            ?? throw new NotFoundException(nameof(Appointment), appointmentId);

        // An old visit gets a message about that visit only, never about what happened on later visits.
        Require(appointment.Status == AppointmentStatus.Scheduled,
            appointment.Outcome == AppointmentOutcome.JobCompleted ? CompletedMessage : NotCurrentMessage);

        await action(new JobContext(workOrder, appointment, userId, _timeProvider.GetUtcNow().UtcDateTime));

        await _unitOfWork.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    /// <summary>
    /// Best-effort removal of stored photo files. Runs even if the request was cancelled, and never replaces the
    /// original error: a file that can't be removed is logged (by its storage path only) and left behind.
    /// </summary>
    private async Task DeleteFilesAsync(IEnumerable<string> storagePaths)
    {
        foreach (var storagePath in storagePaths)
        {
            try
            {
                await _fileStorage.DeleteAsync(storagePath, CancellationToken.None);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Failed to delete stored job photo {StoragePath}.", storagePath);
            }
        }
    }

    private void Audit(JobContext job, AuditAction action, string details) =>
        _auditLog.Add(AuditEvent.Create(AuditTargetType.WorkOrder, job.WorkOrder.Id, action, job.UserId, details, job.UtcNow));

    private static void RequireRecording(WorkOrder workOrder) =>
        Require(workOrder.Status == WorkOrderStatus.InProgress,
            workOrder.Status == WorkOrderStatus.Completed ? CompletedMessage : "Work can only be recorded while the job is in progress.");

    /// <summary>The record must exist on this work order (404) and have been recorded by this person (409).</summary>
    private static void RequireOwn<T>(
        IEnumerable<T> records, Guid id, Guid userId, Func<T, Guid> idOf, Func<T, Guid> ownerOf, string entityName)
    {
        var record = records.SingleOrDefault(r => idOf(r) == id) ?? throw new NotFoundException(entityName, id);
        Require(ownerOf(record) == userId, NotOwnMessage);
    }

    private static string StatusMessage(WorkOrder workOrder) => workOrder.Status switch
    {
        WorkOrderStatus.Completed => CompletedMessage,
        WorkOrderStatus.OnHold => "This job is on hold until another visit is scheduled.",
        _ => $"This can't be done while the job is {workOrder.Status}."
    };

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new ConflictException(message);
        }
    }
}

/// <summary>A labour entry's times (UTC) and optional note.</summary>
public sealed record LabourInput(DateTime StartUtc, DateTime EndUtc, string? Note);

/// <summary>A material usage: description, quantity and unit.</summary>
public sealed record MaterialInput(string Description, decimal Quantity, string Unit);
