using TradeJobbook.Application.Audit;
using TradeJobbook.Application.Common;
using TradeJobbook.Domain.Audit;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.Technicians;

namespace TradeJobbook.Application.Costing;

/// <summary>
/// Scenario 4: technicians' hourly cost rates, each from a New Zealand date onwards. Business Owners only (enforced by
/// the API). Adding and removing a rate lock the technician's row and are audited in the same transaction.
/// </summary>
public sealed class CostRateService
{
    private readonly ICostingRepository _costingRepository;
    private readonly IAuditLog _auditLog;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public CostRateService(
        ICostingRepository costingRepository, IAuditLog auditLog, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    {
        _costingRepository = costingRepository;
        _auditLog = auditLog;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    private DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    /// <exception cref="NotFoundException">The technician does not exist.</exception>
    public async Task<TechnicianCostRatesResult> GetAsync(Guid technicianId, CancellationToken ct) =>
        await _costingRepository.GetCostRatesAsync(technicianId, NewZealandDays.Today(UtcNow), ct)
            ?? throw new NotFoundException(nameof(Technician), technicianId);

    /// <summary>
    /// Adds an hourly cost rate from a date. Labour before that date keeps its earlier rate. A technician can't have two
    /// rates from the same date (DomainException): remove the mistaken one first.
    /// </summary>
    public Task<TechnicianCostRatesResult> AddAsync(
        Guid technicianId, decimal hourlyRate, DateOnly effectiveFrom, Guid actorUserId, CancellationToken ct) =>
        ChangeAsync(technicianId, actorUserId, ct, (technician, utcNow) =>
        {
            var added = technician.AddCostRate(hourlyRate, effectiveFrom, actorUserId, utcNow);
            return (AuditAction.TechnicianCostRateAdded, AuditDetails.CostRate(added));
        });

    /// <exception cref="NotFoundException">The technician, or that rate for them, does not exist.</exception>
    public Task<TechnicianCostRatesResult> RemoveAsync(Guid technicianId, Guid costRateId, Guid actorUserId, CancellationToken ct) =>
        ChangeAsync(technicianId, actorUserId, ct, (technician, _) =>
        {
            var removed = technician.RemoveCostRate(costRateId)
                ?? throw new NotFoundException(nameof(TechnicianCostRate), costRateId);
            return (AuditAction.TechnicianCostRateRemoved, AuditDetails.CostRate(removed));
        });

    private async Task<TechnicianCostRatesResult> ChangeAsync(
        Guid technicianId,
        Guid actorUserId,
        CancellationToken ct,
        Func<Technician, DateTime, (AuditAction Action, string Details)> change)
    {
        await using (var transaction = await _unitOfWork.BeginTransactionAsync(ct))
        {
            var technician = await _costingRepository.GetTechnicianForCostRateChangeAsync(technicianId, ct)
                ?? throw new NotFoundException(nameof(Technician), technicianId);

            var utcNow = UtcNow;
            var (action, details) = change(technician, utcNow);

            _auditLog.Add(AuditEvent.Create(AuditTargetType.Technician, technician.Id, action, actorUserId, details, utcNow));

            await _unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        return await GetAsync(technicianId, ct);
    }
}
