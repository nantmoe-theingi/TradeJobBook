using TradeJobbook.Application.Accounts;
using TradeJobbook.Application.Audit;
using TradeJobbook.Application.Common;
using TradeJobbook.Application.Scheduling;
using TradeJobbook.Application.Trades;
using TradeJobbook.Domain.Audit;
using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.Technicians;
using TradeJobbook.Domain.Trades;

namespace TradeJobbook.Application.Technicians;

/// <summary>
/// Scenario 2: Business Owners and Administrators add technicians and manage their accounts and profiles.
/// </summary>
/// <remarks>
/// Every change runs in one transaction that first locks the technician's row, and writes its audit event in that
/// same transaction. A change that is rejected, or that changes nothing, writes no audit event.
/// Removing a skill, changing working hours, adding time off and deactivating are rejected with an
/// <see cref="AppointmentConflictException"/> if they would break the technician's scheduled appointments that have
/// not yet ended. Scheduling takes the same lock, so a booking can't slip in while a change is being checked.
/// </remarks>
public sealed class TechnicianService
{
    /// <summary>More than every service category in the catalogue; stops oversized requests.</summary>
    public const int MaxSkillsPerRequest = 100;

    private readonly ITechnicianRepository _technicianRepository;
    private readonly ITradeCatalogRepository _tradeCatalogRepository;
    private readonly IAppointmentRepository _appointmentRepository;
    private readonly IUserAccounts _userAccounts;
    private readonly IAuditLog _auditLog;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public TechnicianService(
        ITechnicianRepository technicianRepository,
        ITradeCatalogRepository tradeCatalogRepository,
        IAppointmentRepository appointmentRepository,
        IUserAccounts userAccounts,
        IAuditLog auditLog,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _technicianRepository = technicianRepository;
        _tradeCatalogRepository = tradeCatalogRepository;
        _appointmentRepository = appointmentRepository;
        _userAccounts = userAccounts;
        _auditLog = auditLog;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    private DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    public Task<IReadOnlyList<TechnicianSummary>> ListAsync(CancellationToken ct) => _technicianRepository.ListAsync(ct);

    /// <exception cref="NotFoundException">No technician has this ID.</exception>
    public async Task<TechnicianDetails> GetAsync(Guid technicianId, CancellationToken ct) =>
        await _technicianRepository.GetDetailsAsync(technicianId, UtcNow, ct)
            ?? throw new NotFoundException(nameof(Technician), technicianId);

    /// <summary>
    /// Creates the Technician account and profile together, with a temporary password that must be changed at first
    /// sign-in. The password is returned once and never stored except as a hash.
    /// </summary>
    public async Task<CreatedTechnicianResult> CreateAsync(CreateTechnicianCommand command, Guid actorUserId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var temporaryPassword = TemporaryPassword.Generate();
        var utcNow = UtcNow;

        await using (var transaction = await _unitOfWork.BeginTransactionAsync(ct))
        {
            var userId = await _userAccounts.CreateTechnicianAsync(
                command.Email ?? string.Empty, command.DisplayName ?? string.Empty, temporaryPassword, ct);

            var technician = Technician.Create(userId, command.Phone, utcNow);
            _technicianRepository.Add(technician);

            _auditLog.Add(AuditEvent.Create(
                AuditTargetType.Technician, technician.Id, AuditAction.TechnicianAccountCreated, actorUserId, null, utcNow));

            await _unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return new CreatedTechnicianResult(await GetAsync(technician.Id, ct), temporaryPassword);
        }
    }

    /// <summary>Changes the name (on the account) and phone (on the profile).</summary>
    public Task<TechnicianDetails> UpdateDetailsAsync(
        Guid technicianId, UpdateTechnicianDetailsCommand command, Guid actorUserId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        return ChangeAsync(technicianId, actorUserId, ct, async technician =>
        {
            var changedFields = new List<string>();

            if (await _userAccounts.ChangeDisplayNameAsync(technician.UserId, command.DisplayName ?? string.Empty, ct))
            {
                changedFields.Add("DisplayName");
            }

            if (technician.ChangePhone(command.Phone))
            {
                changedFields.Add("Phone");
            }

            return changedFields.Count == 0
                ? null
                : (AuditAction.TechnicianDetailsChanged, AuditDetails.ChangedFields(changedFields));
        });
    }

    /// <summary>Replaces the technician's skills with the given service categories.</summary>
    /// <exception cref="NotFoundException">The technician or one of the categories does not exist.</exception>
    public Task<TechnicianDetails> SetSkillsAsync(
        Guid technicianId, SetTechnicianSkillsCommand command, Guid actorUserId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var categoryIds = (command.ServiceCategoryIds ?? []).Distinct().ToList();

        if (categoryIds.Count > MaxSkillsPerRequest)
        {
            throw new DomainException($"A technician can have at most {MaxSkillsPerRequest} skills.");
        }

        return ChangeAsync(technicianId, actorUserId, ct, async technician =>
        {
            var categories = new List<ServiceCategory>();

            foreach (var categoryId in categoryIds)
            {
                categories.Add(await _tradeCatalogRepository.GetServiceCategoryByIdAsync(categoryId, ct)
                    ?? throw new NotFoundException(nameof(ServiceCategory), categoryId));
            }

            var changes = technician.SetSkills(categories);

            if (changes.RemovedCategoryIds.Count > 0)
            {
                AppointmentConflictException.ThrowIfAny(ProfileChangeConflicts.ForRemovedSkills(
                    changes.RemovedCategoryIds, await UnfinishedAppointmentsAsync(technician, ct)));
            }

            return changes.HasChanges
                ? (AuditAction.TechnicianSkillsChanged, AuditDetails.SkillsChanged(changes))
                : null;
        });
    }

    /// <summary>Replaces the weekly working hours. Weekdays left out become days off.</summary>
    public Task<TechnicianDetails> SetWorkingHoursAsync(
        Guid technicianId, SetTechnicianWorkingHoursCommand command, Guid actorUserId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        return ChangeAsync(technicianId, actorUserId, ct, async technician =>
        {
            var before = technician.WorkingHours.Select(h => h.ToBlock()).ToList();

            if (!technician.SetWorkingHours(command.Blocks ?? []))
            {
                return null;
            }

            var after = technician.WorkingHours.Select(h => h.ToBlock()).ToList();
            AppointmentConflictException.ThrowIfAny(
                ProfileChangeConflicts.ForWorkingHours(after, await UnfinishedAppointmentsAsync(technician, ct)));

            return (AuditAction.TechnicianWorkingHoursChanged, AuditDetails.WorkingHoursChanged(before, after));
        });
    }

    public async Task<TimeOffResult> AddTimeOffAsync(
        Guid technicianId, AddTimeOffCommand command, Guid actorUserId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        TechnicianTimeOff? added = null;

        await ChangeAsync(technicianId, actorUserId, ct, async technician =>
        {
            // Validated first, so an invalid entry is reported as such rather than as a conflict.
            added = technician.AddTimeOff(command.StartUtc, command.EndUtc, command.Reason ?? string.Empty, UtcNow);

            AppointmentConflictException.ThrowIfAny(ProfileChangeConflicts.ForTimeOff(
                added.StartUtc, added.EndUtc, await UnfinishedAppointmentsAsync(technician, ct)));

            return (AuditAction.TechnicianTimeOffAdded, AuditDetails.TimeOff(added.StartUtc, added.EndUtc));
        });

        return TimeOffResult.From(added!);
    }

    /// <exception cref="NotFoundException">The technician, or that time-off entry for them, does not exist.</exception>
    public Task RemoveTimeOffAsync(Guid technicianId, Guid timeOffId, Guid actorUserId, CancellationToken ct) =>
        ChangeAsync(technicianId, actorUserId, ct, technician =>
        {
            var removed = technician.RemoveTimeOff(timeOffId)
                ?? throw new NotFoundException(nameof(TechnicianTimeOff), timeOffId);

            (AuditAction, string?)? audit =
                (AuditAction.TechnicianTimeOffRemoved, AuditDetails.TimeOff(removed.StartUtc, removed.EndUtc));
            return Task.FromResult(audit);
        });

    /// <summary>
    /// Deactivates the technician. They can no longer sign in, and their existing sessions end within five minutes.
    /// </summary>
    public Task<TechnicianDetails> DeactivateAsync(Guid technicianId, Guid actorUserId, CancellationToken ct) =>
        ChangeAsync(technicianId, actorUserId, ct, async technician =>
        {
            technician.Deactivate();

            // Checked before the account's sessions are ended, which saves.
            AppointmentConflictException.ThrowIfAny(
                ProfileChangeConflicts.ForDeactivation(await UnfinishedAppointmentsAsync(technician, ct)));

            await _userAccounts.EndSessionsAsync(technician.UserId, ct);

            return (AuditAction.TechnicianDeactivated, (string?)null);
        });

    /// <summary>Reactivates the technician; they can sign in again with their existing password.</summary>
    public Task<TechnicianDetails> ReactivateAsync(Guid technicianId, Guid actorUserId, CancellationToken ct) =>
        ChangeAsync(technicianId, actorUserId, ct, technician =>
        {
            technician.Reactivate();

            (AuditAction, string?)? audit = (AuditAction.TechnicianReactivated, null);
            return Task.FromResult(audit);
        });

    /// <summary>
    /// Replaces an active technician's password with a new temporary one that must be changed at next sign-in. Also
    /// clears any lockout and ends the technician's existing sessions within five minutes.
    /// </summary>
    /// <exception cref="ConflictException">The technician is inactive.</exception>
    public async Task<TemporaryPassword> IssueTemporaryPasswordAsync(Guid technicianId, Guid actorUserId, CancellationToken ct)
    {
        var temporaryPassword = TemporaryPassword.Generate();

        await ChangeAsync(technicianId, actorUserId, ct, async technician =>
        {
            if (!technician.IsActive)
            {
                throw new ConflictException("Reactivate the technician before issuing a temporary password.");
            }

            await _userAccounts.IssueTemporaryPasswordAsync(technician.UserId, temporaryPassword, ct);

            return (AuditAction.TemporaryPasswordIssued, (string?)null);
        });

        return temporaryPassword;
    }

    private Task<IReadOnlyList<BookedAppointment>> UnfinishedAppointmentsAsync(Technician technician, CancellationToken ct) =>
        _appointmentRepository.ListUnfinishedForTechnicianAsync(technician.Id, UtcNow, ct);

    /// <summary>
    /// Runs one change to a technician in a transaction: locks and loads the technician, applies the change, and saves
    /// it with its audit event. The change returns the audit action and details, or null if nothing changed (then
    /// nothing is saved). Returns the technician's details after the change.
    /// </summary>
    private async Task<TechnicianDetails> ChangeAsync(
        Guid technicianId,
        Guid actorUserId,
        CancellationToken ct,
        Func<Technician, Task<(AuditAction Action, string? Details)?>> change)
    {
        await using (var transaction = await _unitOfWork.BeginTransactionAsync(ct))
        {
            var technician = await _technicianRepository.GetForUpdateAsync(technicianId, ct)
                ?? throw new NotFoundException(nameof(Technician), technicianId);

            var audit = await change(technician);

            if (audit is { } auditEntry)
            {
                _auditLog.Add(AuditEvent.Create(
                    AuditTargetType.Technician, technician.Id, auditEntry.Action, actorUserId, auditEntry.Details, UtcNow));

                await _unitOfWork.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }
        }

        return await GetAsync(technicianId, ct);
    }
}
