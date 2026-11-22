using Microsoft.EntityFrameworkCore;
using TradeJobbook.Application.Technicians;
using TradeJobbook.Domain.Technicians;

namespace TradeJobbook.Infrastructure.Persistence.Repositories;

internal sealed class TechnicianRepository : ITechnicianRepository
{
    private readonly AppDbContext _dbContext;

    public TechnicianRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<TechnicianSummary>> ListAsync(CancellationToken ct)
    {
        var rows = await (
                from technician in _dbContext.Technicians.AsNoTracking()
                join user in _dbContext.Users on technician.UserId equals user.Id
                orderby user.DisplayName, technician.Id
                select new
                {
                    technician.Id,
                    user.DisplayName,
                    user.Email,
                    technician.Phone,
                    technician.IsActive,
                    SkillIds = technician.Skills.Select(s => s.ServiceCategoryId).ToList()
                })
            .ToListAsync(ct);

        return rows
            .Select(r => new TechnicianSummary(r.Id, r.DisplayName, r.Email ?? string.Empty, r.Phone, r.IsActive, r.SkillIds))
            .ToList();
    }

    public async Task<TechnicianDetails?> GetDetailsAsync(Guid technicianId, DateTime utcNow, CancellationToken ct)
    {
        var technician = await _dbContext.Technicians
            .AsNoTracking()
            .AsSplitQuery()
            .Include(t => t.Skills)
            .Include(t => t.WorkingHours)
            .Include(t => t.TimeOff)
            .SingleOrDefaultAsync(t => t.Id == technicianId, ct);

        if (technician is null)
        {
            return null;
        }

        var account = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == technician.UserId)
            .Select(u => new { u.DisplayName, u.Email })
            .SingleAsync(ct);

        return new TechnicianDetails(
            technician.Id,
            technician.UserId,
            account.DisplayName,
            account.Email ?? string.Empty,
            technician.Phone,
            technician.IsActive,
            technician.CreatedAtUtc,
            technician.Skills.Select(s => s.ServiceCategoryId).Order().ToList(),
            technician.WorkingHours
                .Select(h => h.ToBlock())
                .OrderBy(b => Weekdays.MondayFirst(b.DayOfWeek))
                .ToList(),
            technician.TimeOff
                .Where(t => t.EndUtc > utcNow)
                .OrderBy(t => t.StartUtc)
                .Select(TimeOffResult.From)
                .ToList());
    }

    public async Task<Technician?> GetForUpdateAsync(Guid technicianId, CancellationToken ct)
    {
        // Row lock held until the surrounding transaction commits or rolls back.
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM \"Technicians\" WHERE \"Id\" = {technicianId} FOR UPDATE", ct);

        return await _dbContext.Technicians
            .AsSplitQuery()
            .Include(t => t.Skills)
            .Include(t => t.WorkingHours)
            .Include(t => t.TimeOff)
            .SingleOrDefaultAsync(t => t.Id == technicianId, ct);
    }

    public async Task<IReadOnlyList<TechnicianProfile>> ListProfilesAsync(CancellationToken ct)
    {
        var technicians = await _dbContext.Technicians
            .AsNoTracking()
            .AsSplitQuery()
            .Include(t => t.Skills)
            .Include(t => t.WorkingHours)
            .Include(t => t.TimeOff)
            .ToListAsync(ct);

        var userIds = technicians.Select(t => t.UserId).ToList();
        var names = await _dbContext.Users
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        return technicians
            .Select(t => new TechnicianProfile(t, names.GetValueOrDefault(t.UserId, string.Empty)))
            .OrderBy(p => p.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.Technician.Id)
            .ToList();
    }

    public Task<Guid?> GetIdByUserIdAsync(Guid userId, CancellationToken ct) =>
        _dbContext.Technicians
            .AsNoTracking()
            .Where(t => t.UserId == userId)
            .Select(t => (Guid?)t.Id)
            .SingleOrDefaultAsync(ct);

    public Task<bool> IsDeactivatedTechnicianAsync(Guid userId, CancellationToken ct) =>
        _dbContext.Technicians.AnyAsync(t => t.UserId == userId && !t.IsActive, ct);

    public void Add(Technician technician)
    {
        ArgumentNullException.ThrowIfNull(technician);

        _dbContext.Technicians.Add(technician);
    }
}
