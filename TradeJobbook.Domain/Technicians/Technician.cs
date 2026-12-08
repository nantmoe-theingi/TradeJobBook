using System.Globalization;
using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Trades;

namespace TradeJobbook.Domain.Technicians;

/// <summary>
/// A technician's work profile: skills, weekly working hours and time off. The sign-in account (with the name and
/// email) is stored separately and linked by <see cref="UserId"/>.
/// </summary>
/// <remarks>
/// These methods check each change on its own. Whether a change conflicts with the technician's booked appointments
/// is checked by the Application layer before calling them.
/// </remarks>
public sealed class Technician
{
    public const int PhoneMaxLength = 30;

    public static readonly TimeOnly DefaultStartTime = new(8, 0);
    public static readonly TimeOnly DefaultEndTime = new(17, 0);

    private readonly List<TechnicianSkill> _skills = new();
    private readonly List<TechnicianWorkingHours> _workingHours = new();
    private readonly List<TechnicianTimeOff> _timeOff = new();
    private readonly List<TechnicianCostRate> _costRates = new();

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string? Phone { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public IReadOnlyCollection<TechnicianSkill> Skills => _skills.AsReadOnly();
    public IReadOnlyCollection<TechnicianWorkingHours> WorkingHours => _workingHours.AsReadOnly();
    public IReadOnlyCollection<TechnicianTimeOff> TimeOff => _timeOff.AsReadOnly();

    /// <summary>Hourly cost rates, each from a New Zealand date onwards (Scenario 4). Only loaded when needed.</summary>
    public IReadOnlyCollection<TechnicianCostRate> CostRates => _costRates.AsReadOnly();

    // Required by Entity Framework Core when loading from the database.
    private Technician()
    {
    }

    /// <summary>Creates an active technician with no skills and the default hours: Monday–Friday, 08:00–17:00.</summary>
    public static Technician Create(Guid userId, string? phone, DateTime utcNow)
    {
        var technician = new Technician
        {
            Id = Guid.NewGuid(),
            UserId = Guard.NotEmpty(userId, "User"),
            Phone = NormalisePhone(phone),
            IsActive = true,
            CreatedAtUtc = Guard.Utc(utcNow, "Created date")
        };

        foreach (var day in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday })
        {
            technician._workingHours.Add(
                new TechnicianWorkingHours(technician.Id, new WorkingHoursBlock(day, DefaultStartTime, DefaultEndTime)));
        }

        return technician;
    }

    /// <summary>Returns true if the phone number changed.</summary>
    public bool ChangePhone(string? phone)
    {
        var newPhone = NormalisePhone(phone);

        if (newPhone == Phone)
        {
            return false;
        }

        Phone = newPhone;
        return true;
    }

    public bool HasSkill(Guid serviceCategoryId) => _skills.Any(s => s.ServiceCategoryId == serviceCategoryId);

    /// <summary>
    /// Replaces the technician's skills. Newly added categories must be active; a category that was deactivated
    /// after being assigned may be kept. Returns what was added and removed (for the audit record).
    /// </summary>
    public SkillChanges SetSkills(IEnumerable<ServiceCategory> serviceCategories)
    {
        ArgumentNullException.ThrowIfNull(serviceCategories);

        var requested = serviceCategories.DistinctBy(c => c.Id).ToList();
        var currentIds = _skills.Select(s => s.ServiceCategoryId).ToHashSet();
        var requestedIds = requested.Select(c => c.Id).ToHashSet();

        var added = requested.Where(c => !currentIds.Contains(c.Id)).ToList();

        if (added.Any(c => !c.IsActive))
        {
            throw new DomainException("Inactive service categories cannot be added as skills.");
        }

        var removedIds = currentIds.Where(id => !requestedIds.Contains(id)).ToList();

        _skills.RemoveAll(s => removedIds.Contains(s.ServiceCategoryId));
        _skills.AddRange(added.Select(c => new TechnicianSkill(Id, c.Id)));

        return new SkillChanges(added.Select(c => c.Id).ToList(), removedIds);
    }

    /// <summary>
    /// Replaces the weekly working hours: at most one block per weekday, each starting before it ends.
    /// Weekdays left out become days off. Returns true if anything changed.
    /// </summary>
    public bool SetWorkingHours(IEnumerable<WorkingHoursBlock> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);

        var newBlocks = blocks.ToList();

        foreach (var block in newBlocks)
        {
            Guard.DefinedEnum(block.DayOfWeek, "Day of week");

            if (block.StartTime >= block.EndTime)
            {
                throw new DomainException($"Working hours on {block.DayOfWeek} must start before they end.");
            }
        }

        if (newBlocks.GroupBy(b => b.DayOfWeek).Any(g => g.Count() > 1))
        {
            throw new DomainException("Each weekday can have only one block of working hours.");
        }

        var current = _workingHours.Select(h => h.ToBlock()).ToHashSet();

        if (current.SetEquals(newBlocks))
        {
            return false;
        }

        // Update days in place rather than removing and re-adding them, so each weekday keeps one tracked row.
        _workingHours.RemoveAll(h => newBlocks.All(b => b.DayOfWeek != h.DayOfWeek));

        foreach (var block in newBlocks)
        {
            var existing = _workingHours.SingleOrDefault(h => h.DayOfWeek == block.DayOfWeek);

            if (existing is null)
            {
                _workingHours.Add(new TechnicianWorkingHours(Id, block));
            }
            else
            {
                existing.ChangeTimes(block.StartTime, block.EndTime);
            }
        }

        return true;
    }

    public TechnicianTimeOff AddTimeOff(DateTime startUtc, DateTime endUtc, string reason, DateTime utcNow)
    {
        var timeOff = TechnicianTimeOff.Create(Id, startUtc, endUtc, reason, utcNow);

        _timeOff.Add(timeOff);

        return timeOff;
    }

    /// <summary>Removes a time-off entry. Returns the removed entry, or null if the technician has no such entry.</summary>
    public TechnicianTimeOff? RemoveTimeOff(Guid timeOffId)
    {
        var timeOff = _timeOff.SingleOrDefault(t => t.Id == timeOffId);

        if (timeOff is not null)
        {
            _timeOff.Remove(timeOff);
        }

        return timeOff;
    }

    /// <summary>
    /// Adds an hourly cost rate from a New Zealand date onwards. Earlier work keeps the rate that applied then. There
    /// can be only one rate per date; to correct one, remove it and add the right rate.
    /// </summary>
    public TechnicianCostRate AddCostRate(decimal hourlyRate, DateOnly effectiveFrom, Guid setByUserId, DateTime utcNow)
    {
        if (_costRates.Any(r => r.EffectiveFrom == effectiveFrom))
        {
            throw new DomainException(
                $"This technician already has a cost rate from {effectiveFrom.ToString("d MMM yyyy", CultureInfo.InvariantCulture)}. " +
                "Remove it first to replace it.");
        }

        var costRate = TechnicianCostRate.Create(Id, hourlyRate, effectiveFrom, setByUserId, utcNow);

        _costRates.Add(costRate);

        return costRate;
    }

    /// <summary>Removes a mistaken cost rate. Returns the removed rate, or null if the technician has no such rate.</summary>
    public TechnicianCostRate? RemoveCostRate(Guid costRateId)
    {
        var costRate = _costRates.SingleOrDefault(r => r.Id == costRateId);

        if (costRate is not null)
        {
            _costRates.Remove(costRate);
        }

        return costRate;
    }

    /// <summary>The hourly cost rate that applies on a New Zealand date, or null if none applies yet.</summary>
    public decimal? CostRateOn(DateOnly date) =>
        _costRates.Where(r => r.EffectiveFrom <= date).MaxBy(r => r.EffectiveFrom)?.HourlyRate;

    public void Deactivate()
    {
        if (!IsActive)
        {
            throw new DomainException("The technician is already inactive.");
        }

        IsActive = false;
    }

    public void Reactivate()
    {
        if (IsActive)
        {
            throw new DomainException("The technician is already active.");
        }

        IsActive = true;
    }

    private static string? NormalisePhone(string? phone)
    {
        var normalised = Guard.Optional(phone, PhoneMaxLength, "Phone");

        if (normalised is not null && !PhoneNumber.IsValid(normalised))
        {
            throw new DomainException(PhoneNumber.InvalidFormatMessage);
        }

        return normalised;
    }
}

/// <summary>The service categories added to and removed from a technician's skills by one change.</summary>
public sealed record SkillChanges(IReadOnlyList<Guid> AddedCategoryIds, IReadOnlyList<Guid> RemovedCategoryIds)
{
    public bool HasChanges => AddedCategoryIds.Count > 0 || RemovedCategoryIds.Count > 0;
}
