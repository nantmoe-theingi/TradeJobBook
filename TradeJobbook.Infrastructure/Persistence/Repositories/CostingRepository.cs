using Microsoft.EntityFrameworkCore;
using TradeJobbook.Application.Costing;
using TradeJobbook.Domain.Technicians;
using TradeJobbook.Domain.WorkOrders;

namespace TradeJobbook.Infrastructure.Persistence.Repositories;

internal sealed class CostingRepository : ICostingRepository
{
    private readonly AppDbContext _dbContext;

    public CostingRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<TechnicianCostRatesResult?> GetCostRatesAsync(Guid technicianId, DateOnly today, CancellationToken ct)
    {
        var technician = await _dbContext.Technicians.AsNoTracking()
            .Include(t => t.CostRates)
            .SingleOrDefaultAsync(t => t.Id == technicianId, ct);

        if (technician is null)
        {
            return null;
        }

        var names = await JobLookups.UserNamesAsync(
            _dbContext, technician.CostRates.Select(r => (Guid?)r.CreatedByUserId).Append(technician.UserId), ct);
        string NameOf(Guid userId) => names.GetValueOrDefault(userId, string.Empty);

        return new TechnicianCostRatesResult(
            technician.Id,
            NameOf(technician.UserId),
            technician.CostRateOn(today),
            technician.CostRates
                .OrderByDescending(r => r.EffectiveFrom)
                .Select(r => new CostRateResult(r.Id, r.HourlyRate, r.EffectiveFrom, NameOf(r.CreatedByUserId), r.CreatedAtUtc))
                .ToList());
    }

    public async Task<Technician?> GetTechnicianForCostRateChangeAsync(Guid technicianId, CancellationToken ct)
    {
        // Row lock held until the surrounding transaction commits or rolls back.
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM \"Technicians\" WHERE \"Id\" = {technicianId} FOR UPDATE", ct);

        return await _dbContext.Technicians
            .Include(t => t.CostRates)
            .SingleOrDefaultAsync(t => t.Id == technicianId, ct);
    }

    public async Task<WorkOrderCostingResult?> GetWorkOrderCostingAsync(Guid workOrderId, CancellationToken ct)
    {
        var workOrder = await _dbContext.WorkOrders.AsNoTracking().SingleOrDefaultAsync(w => w.Id == workOrderId, ct);

        if (workOrder is null)
        {
            return null;
        }

        // Records saved together share a time; the ID keeps their order stable.
        var materials = await _dbContext.MaterialUsages.AsNoTracking()
            .Where(m => m.WorkOrderId == workOrderId)
            .OrderBy(m => m.CreatedAtUtc).ThenBy(m => m.Id)
            .ToListAsync(ct);
        var costs = await _dbContext.JobCosts.AsNoTracking()
            .Where(c => c.WorkOrderId == workOrderId)
            .OrderBy(c => c.CreatedAtUtc).ThenBy(c => c.Id)
            .ToListAsync(ct);

        var names = await JobLookups.UserNamesAsync(
            _dbContext,
            materials.Select(m => m.UnitCostSetByUserId)
                .Concat(costs.SelectMany(c => new[] { (Guid?)c.CreatedByUserId, c.ChangedByUserId }))
                .Append(workOrder.CustomerChargeSetByUserId),
            ct);
        string? NameOf(Guid? userId) => userId is { } id ? names.GetValueOrDefault(id, string.Empty) : null;

        return new WorkOrderCostingResult(
            workOrder.Id,
            workOrder.ReferenceNumber,
            workOrder.Status,
            workOrder.CustomerCharge,
            NameOf(workOrder.CustomerChargeSetByUserId),
            workOrder.CustomerChargeSetAtUtc,
            materials.Select(m => new MaterialCostResult(
                m.Id, m.Description, m.Quantity, m.Unit, m.UnitCost, NameOf(m.UnitCostSetByUserId), m.UnitCostSetAtUtc)).ToList(),
            costs.Select(c => new JobCostResult(
                c.Id, c.Type, c.Description, c.Amount, NameOf(c.CreatedByUserId)!, c.CreatedAtUtc,
                NameOf(c.ChangedByUserId), c.ChangedAtUtc)).ToList());
    }

    public async Task<WorkOrder?> GetWorkOrderForCostingAsync(Guid workOrderId, CancellationToken ct)
    {
        // Row lock held until the surrounding transaction commits or rolls back.
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM \"WorkOrders\" WHERE \"Id\" = {workOrderId} FOR UPDATE", ct);

        return await _dbContext.WorkOrders
            .AsSplitQuery()
            .Include(w => w.MaterialUsages)
            .Include(w => w.Costs)
            .SingleOrDefaultAsync(w => w.Id == workOrderId, ct);
    }
}
