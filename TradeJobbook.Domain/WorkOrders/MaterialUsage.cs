using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.WorkOrders;

/// <summary>
/// A part or material used on a work order: what, how much, and the unit. Recorded through
/// <see cref="WorkOrder.AddMaterial"/>; only the person who recorded it may change or delete it. Once the job is
/// completed, the office enters its <see cref="UnitCost"/> for job costing (Scenario 4); technicians never see it.
/// </summary>
public sealed class MaterialUsage
{
    public const int DescriptionMaxLength = 200;
    public const int UnitMaxLength = 20;
    public const decimal MaxQuantity = 99_999_999.99m;

    public Guid Id { get; private set; }
    public Guid WorkOrderId { get; private set; }

    /// <summary>The visit during which this was recorded.</summary>
    public Guid AppointmentId { get; private set; }

    public string Description { get; private set; } = null!;
    public decimal Quantity { get; private set; }

    /// <summary>For example "each", "m", "L" or "kg".</summary>
    public string Unit { get; private set; } = null!;

    public Guid CreatedByUserId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    /// <summary>NZD per unit, excluding GST; null until the office enters it.</summary>
    public decimal? UnitCost { get; private set; }

    public Guid? UnitCostSetByUserId { get; private set; }
    public DateTime? UnitCostSetAtUtc { get; private set; }

    // Required by Entity Framework Core when loading from the database.
    private MaterialUsage()
    {
    }

    internal static MaterialUsage Create(
        Guid workOrderId, Guid appointmentId, string description, decimal quantity, string unit, Guid createdByUserId, DateTime utcNow)
    {
        return new MaterialUsage
        {
            Id = Guid.NewGuid(),
            WorkOrderId = Guard.NotEmpty(workOrderId, "Work order"),
            AppointmentId = Guard.NotEmpty(appointmentId, "Appointment"),
            Description = Guard.Required(description, DescriptionMaxLength, "Material"),
            Quantity = ValidateQuantity(quantity),
            Unit = Guard.Required(unit, UnitMaxLength, "Unit"),
            CreatedByUserId = Guard.NotEmpty(createdByUserId, "Recorded by"),
            CreatedAtUtc = Guard.Utc(utcNow, nameof(utcNow))
        };
    }

    /// <summary>Changes the details. Returns what changed (for the audit record), with the old and new quantity.</summary>
    internal MaterialUsageChange Change(string description, decimal quantity, string unit)
    {
        var newDescription = Guard.Required(description, DescriptionMaxLength, "Material");
        var newQuantity = ValidateQuantity(quantity);
        var newUnit = Guard.Required(unit, UnitMaxLength, "Unit");

        var changedFields = new List<string>();
        if (newDescription != Description) changedFields.Add("Description");
        if (newQuantity != Quantity) changedFields.Add("Quantity");
        if (newUnit != Unit) changedFields.Add("Unit");

        var change = new MaterialUsageChange(changedFields, Quantity, Unit, newQuantity, newUnit);

        Description = newDescription;
        Quantity = newQuantity;
        Unit = newUnit;

        return change;
    }

    /// <summary>Sets the unit cost. Returns the old and new cost (for the audit record); who and when change only if it changed.</summary>
    internal AmountChange SetUnitCost(decimal unitCost, Guid setByUserId, DateTime utcNow)
    {
        var newUnitCost = Money.Amount(unitCost, "Unit cost");
        var setBy = Guard.NotEmpty(setByUserId, "Set by");
        var setAt = Guard.Utc(utcNow, nameof(utcNow));

        var change = new AmountChange(UnitCost, newUnitCost);

        if (change.HasChanged)
        {
            UnitCost = newUnitCost;
            UnitCostSetByUserId = setBy;
            UnitCostSetAtUtc = setAt;
        }

        return change;
    }

    private static decimal ValidateQuantity(decimal quantity)
    {
        if (quantity <= 0 || quantity > MaxQuantity || decimal.Round(quantity, 2) != quantity)
        {
            throw new DomainException("Quantity must be greater than 0, with at most 2 decimal places.");
        }

        return quantity;
    }
}

/// <summary>What one change to a material usage altered: field names, and the quantity and unit before and after.</summary>
public sealed record MaterialUsageChange(
    IReadOnlyList<string> ChangedFields, decimal OldQuantity, string OldUnit, decimal NewQuantity, string NewUnit)
{
    public bool HasChanges => ChangedFields.Count > 0;
}
