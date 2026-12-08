using TradeJobbook.Domain.WorkOrders;

namespace TradeJobbook.Application.Costing;

/// <summary>
/// A technician's hourly cost rates (what the business pays, not what it charges), newest effective date first, with
/// the rate that applies today in New Zealand (null if none applies yet). Business Owners only.
/// </summary>
public sealed record TechnicianCostRatesResult(
    Guid TechnicianId, string TechnicianName, decimal? CurrentHourlyRate, IReadOnlyList<CostRateResult> Rates);

public sealed record CostRateResult(
    Guid Id, decimal HourlyRate, DateOnly EffectiveFrom, string CreatedByName, DateTime CreatedAtUtc);

/// <summary>
/// The money figures the office enters on a work order: the customer charge, a unit cost on each material line, and
/// travel and other costs. Contains no cost rates, labour cost, totals or profit, so it can be shown to Administrators.
/// </summary>
public sealed record WorkOrderCostingResult(
    Guid WorkOrderId,
    string ReferenceNumber,
    WorkOrderStatus Status,
    decimal? CustomerCharge,
    string? CustomerChargeSetByName,
    DateTime? CustomerChargeSetAtUtc,
    IReadOnlyList<MaterialCostResult> Materials,
    IReadOnlyList<JobCostResult> Costs);

/// <summary>A material usage line, oldest first, with its unit cost if one has been entered.</summary>
public sealed record MaterialCostResult(
    Guid MaterialUsageId,
    string Description,
    decimal Quantity,
    string Unit,
    decimal? UnitCost,
    string? UnitCostSetByName,
    DateTime? UnitCostSetAtUtc);

/// <summary>A travel or other cost line, oldest first.</summary>
public sealed record JobCostResult(
    Guid Id,
    JobCostType Type,
    string Description,
    decimal Amount,
    string CreatedByName,
    DateTime CreatedAtUtc,
    string? ChangedByName,
    DateTime? ChangedAtUtc);

/// <summary>A travel or other cost line's details.</summary>
public sealed record JobCostInput(JobCostType Type, string Description, decimal Amount);
