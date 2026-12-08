using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradeJobbook.Api.Authentication;
using TradeJobbook.Api.Models.Costing;
using TradeJobbook.Application.Costing;

namespace TradeJobbook.Api.Controllers;

/// <summary>
/// A technician's hourly cost rates (Scenario 4): what the business pays per hour, each from a New Zealand date
/// onwards. Business Owner only; Administrators and Technicians get 403.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.OwnerOnly)]
[Route("api/technicians/{technicianId:guid}/cost-rates")]
public sealed class TechnicianCostRatesController : ControllerBase
{
    private readonly CostRateService _costRateService;

    public TechnicianCostRatesController(CostRateService costRateService)
    {
        _costRateService = costRateService;
    }

    [HttpGet]
    [ProducesResponseType<TechnicianCostRatesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TechnicianCostRatesResponse>> Get(Guid technicianId, CancellationToken cancellationToken) =>
        Ok(TechnicianCostRatesResponse.From(await _costRateService.GetAsync(technicianId, cancellationToken)));

    /// <summary>
    /// Adds a rate from a date; labour before that date keeps its earlier rate. A second rate from the same date returns
    /// 400: remove the mistaken rate first. Returns the updated rates.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<TechnicianCostRatesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TechnicianCostRatesResponse>> Add(
        Guid technicianId, AddCostRateRequest request, CancellationToken cancellationToken) =>
        Ok(TechnicianCostRatesResponse.From(await _costRateService.AddAsync(
            technicianId, request.HourlyRate!.Value, request.EffectiveFrom!.Value, User.GetUserId(), cancellationToken)));

    /// <summary>Removes a mistaken rate. Returns the updated rates.</summary>
    [HttpDelete("{costRateId:guid}")]
    [ProducesResponseType<TechnicianCostRatesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TechnicianCostRatesResponse>> Remove(
        Guid technicianId, Guid costRateId, CancellationToken cancellationToken) =>
        Ok(TechnicianCostRatesResponse.From(
            await _costRateService.RemoveAsync(technicianId, costRateId, User.GetUserId(), cancellationToken)));
}
