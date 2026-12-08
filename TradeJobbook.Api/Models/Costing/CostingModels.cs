using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using TradeJobbook.Application.Costing;
using TradeJobbook.Domain.WorkOrders;

namespace TradeJobbook.Api.Models.Costing;

// All amounts are New Zealand dollars excluding GST, in dollars and cents.

/// <summary>Request body for adding a technician's hourly cost rate from a New Zealand date, for example "2026-12-01".</summary>
public sealed record AddCostRateRequest([Required] decimal? HourlyRate, [Required] DateOnly? EffectiveFrom);

/// <summary>
/// A technician's hourly cost rates, newest effective date first, and the rate that applies today (null if none
/// applies yet). Business Owners only.
/// </summary>
public sealed record TechnicianCostRatesResponse(
    Guid TechnicianId, string TechnicianName, decimal? CurrentHourlyRate, IReadOnlyList<CostRateResponse> Rates)
{
    public static TechnicianCostRatesResponse From(TechnicianCostRatesResult result) => new(
        result.TechnicianId,
        result.TechnicianName,
        result.CurrentHourlyRate,
        result.Rates.Select(r => new CostRateResponse(r.Id, r.HourlyRate, r.EffectiveFrom, r.CreatedByName, r.CreatedAtUtc)).ToList());
}

public sealed record CostRateResponse(Guid Id, decimal HourlyRate, DateOnly EffectiveFrom, string CreatedByName, DateTime CreatedAtUtc);

/// <summary>Request body for setting the customer charge.</summary>
public sealed record SetCustomerChargeRequest([Required] decimal? Amount);

/// <summary>Request body for setting a material line's unit cost.</summary>
public sealed record SetUnitCostRequest([Required] decimal? UnitCost);

/// <summary>Request body for adding or changing a cost line. Type is Travel or Other; the description is up to 200 characters.</summary>
public sealed record JobCostRequest(
    [property: JsonConverter(typeof(JsonStringEnumConverter))][Required] JobCostType? Type,
    string? Description,
    [Required] decimal? Amount)
{
    // [Required] has already guaranteed the nullable values are present when this is called.
    public JobCostInput ToInput() => new(Type!.Value, Description ?? string.Empty, Amount!.Value);
}

/// <summary>
/// The money figures entered on a work order: the customer charge, a unit cost on each material line, and travel and
/// other costs. Contains no cost rates, labour cost, totals or profit. Status and Type are returned as names.
/// </summary>
public sealed record WorkOrderCostingResponse(
    Guid WorkOrderId,
    string ReferenceNumber,
    string Status,
    decimal? CustomerCharge,
    string? CustomerChargeSetByName,
    DateTime? CustomerChargeSetAtUtc,
    IReadOnlyList<MaterialCostResponse> Materials,
    IReadOnlyList<JobCostResponse> Costs)
{
    public static WorkOrderCostingResponse From(WorkOrderCostingResult result) => new(
        result.WorkOrderId,
        result.ReferenceNumber,
        result.Status.ToString(),
        result.CustomerCharge,
        result.CustomerChargeSetByName,
        result.CustomerChargeSetAtUtc,
        result.Materials.Select(m => new MaterialCostResponse(
            m.MaterialUsageId, m.Description, m.Quantity, m.Unit, m.UnitCost, m.UnitCostSetByName, m.UnitCostSetAtUtc)).ToList(),
        result.Costs.Select(c => new JobCostResponse(
            c.Id, c.Type.ToString(), c.Description, c.Amount, c.CreatedByName, c.CreatedAtUtc, c.ChangedByName, c.ChangedAtUtc)).ToList());
}

public sealed record MaterialCostResponse(
    Guid MaterialUsageId,
    string Description,
    decimal Quantity,
    string Unit,
    decimal? UnitCost,
    string? UnitCostSetByName,
    DateTime? UnitCostSetAtUtc);

public sealed record JobCostResponse(
    Guid Id,
    string Type,
    string Description,
    decimal Amount,
    string CreatedByName,
    DateTime CreatedAtUtc,
    string? ChangedByName,
    DateTime? ChangedAtUtc);
