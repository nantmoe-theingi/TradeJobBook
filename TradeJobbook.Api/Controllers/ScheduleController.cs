using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradeJobbook.Api.Authentication;
using TradeJobbook.Api.Models.Scheduling;
using TradeJobbook.Application.Scheduling;

namespace TradeJobbook.Api.Controllers;

/// <summary>The weekly schedule (Scenario 2). Business Owner or Administrator only.</summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.ManageWorkOrders)]
[Route("api/schedule")]
public sealed class ScheduleController : ControllerBase
{
    private readonly SchedulingService _schedulingService;

    public ScheduleController(SchedulingService schedulingService)
    {
        _schedulingService = schedulingService;
    }

    /// <summary>
    /// One New Zealand week: start must be a Monday (yyyy-MM-dd). Optionally only technicians with a skill in one trade.
    /// </summary>
    [HttpGet("week")]
    [ProducesResponseType<WeekScheduleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WeekScheduleResponse>> Week(
        [FromQuery, Required] DateOnly? start, [FromQuery] Guid? tradeTypeId, CancellationToken cancellationToken) =>
        Ok(WeekScheduleResponse.From(await _schedulingService.GetWeekAsync(start!.Value, tradeTypeId, cancellationToken)));
}
