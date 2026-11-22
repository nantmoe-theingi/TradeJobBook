using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradeJobbook.Api.Authentication;
using TradeJobbook.Api.Models.Scheduling;
using TradeJobbook.Application.Scheduling;

namespace TradeJobbook.Api.Controllers;

/// <summary>
/// The signed-in technician's own appointments (My jobs, Scenario 2): read-only, and only their own. Responses hold
/// customers' contact details, so they are never cached.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.TechnicianOnly)]
[Route("api/me/appointments")]
public sealed class MyAppointmentsController : ControllerBase
{
    private readonly MyJobsService _myJobsService;

    public MyAppointmentsController(MyJobsService myJobsService)
    {
        _myJobsService = myJobsService;
    }

    /// <summary>
    /// Scheduled appointments starting on New Zealand days from to (yyyy-MM-dd, inclusive), earliest first. Defaults to
    /// today and the next 13 days; at most 31 days.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<MyJobsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MyJobsResponse>> List(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken)
    {
        var jobs = await _myJobsService.ListAsync(User.GetUserId(), from, to, cancellationToken);

        Response.Headers.CacheControl = "private, no-store";
        return Ok(MyJobsResponse.Create(jobs));
    }

    /// <summary>One of the technician's scheduled appointments; 404 for anyone else's.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<MyJobResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MyJobResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        var job = await _myJobsService.GetAsync(User.GetUserId(), id, cancellationToken);

        Response.Headers.CacheControl = "private, no-store";
        return Ok(MyJobResponse.From(job));
    }
}
