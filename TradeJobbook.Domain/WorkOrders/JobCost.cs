using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.WorkOrders;

/// <summary>
/// A cost on a completed job other than labour and materials, such as travel (the blueprint's JobCost: "additional
/// costs and expenses"). Entered by the office through <see cref="WorkOrder.AddCost"/>; any office user may change or
/// delete it.
/// </summary>
public sealed class JobCost
{
    public const int DescriptionMaxLength = 200;

    public Guid Id { get; private set; }
    public Guid WorkOrderId { get; private set; }
    public JobCostType Type { get; private set; }
    public string Description { get; private set; } = null!;

    /// <summary>NZD, excluding GST.</summary>
    public decimal Amount { get; private set; }

    public Guid CreatedByUserId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    /// <summary>Who last changed it and when; null until it is first changed.</summary>
    public Guid? ChangedByUserId { get; private set; }
    public DateTime? ChangedAtUtc { get; private set; }

    // Required by Entity Framework Core when loading from the database.
    private JobCost()
    {
    }

    internal static JobCost Create(
        Guid workOrderId, JobCostType type, string description, decimal amount, Guid createdByUserId, DateTime utcNow)
    {
        return new JobCost
        {
            Id = Guid.NewGuid(),
            WorkOrderId = Guard.NotEmpty(workOrderId, "Work order"),
            Type = Guard.DefinedEnum(type, "Cost type"),
            Description = Guard.Required(description, DescriptionMaxLength, "Cost description"),
            Amount = Money.Amount(amount, "Cost amount"),
            CreatedByUserId = Guard.NotEmpty(createdByUserId, "Added by"),
            CreatedAtUtc = Guard.Utc(utcNow, nameof(utcNow))
        };
    }

    /// <summary>Changes the details. Returns what changed (for the audit record), with the old and new type and amount.</summary>
    internal JobCostChange Change(JobCostType type, string description, decimal amount, Guid changedByUserId, DateTime utcNow)
    {
        var newType = Guard.DefinedEnum(type, "Cost type");
        var newDescription = Guard.Required(description, DescriptionMaxLength, "Cost description");
        var newAmount = Money.Amount(amount, "Cost amount");
        var changedBy = Guard.NotEmpty(changedByUserId, "Changed by");
        var changedAt = Guard.Utc(utcNow, nameof(utcNow));

        var changedFields = new List<string>();
        if (newType != Type) changedFields.Add("Type");
        if (newDescription != Description) changedFields.Add("Description");
        if (newAmount != Amount) changedFields.Add("Amount");

        var change = new JobCostChange(changedFields, Type, Amount, newType, newAmount);

        if (change.HasChanges)
        {
            Type = newType;
            Description = newDescription;
            Amount = newAmount;
            ChangedByUserId = changedBy;
            ChangedAtUtc = changedAt;
        }

        return change;
    }
}

public enum JobCostType
{
    Travel = 1,
    Other = 2
}

/// <summary>What one change to a job cost altered: field names, and the type and amount before and after.</summary>
public sealed record JobCostChange(
    IReadOnlyList<string> ChangedFields, JobCostType OldType, decimal OldAmount, JobCostType NewType, decimal NewAmount)
{
    public bool HasChanges => ChangedFields.Count > 0;
}
