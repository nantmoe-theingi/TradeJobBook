using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradeJobbook.Api.Authentication;
using TradeJobbook.Api.Models.Technicians;
using TradeJobbook.Application.Technicians;

namespace TradeJobbook.Api.Controllers;

/// <summary>
/// Technician accounts and profiles (Scenario 2): add technicians, edit their details, skills, working hours and time
/// off, deactivate or reactivate them, and issue temporary passwords. Business Owner or Administrator only.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.ManageTechnicians)]
[Route("api/technicians")]
public sealed class TechniciansController : ControllerBase
{
    private readonly TechnicianService _technicianService;

    public TechniciansController(TechnicianService technicianService)
    {
        _technicianService = technicianService;
    }

    /// <summary>All technicians, active and inactive, ordered by name.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TechnicianSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TechnicianSummaryResponse>>> List(CancellationToken cancellationToken)
    {
        var technicians = await _technicianService.ListAsync(cancellationToken);

        return Ok(technicians.Select(TechnicianSummaryResponse.From).ToList());
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<TechnicianResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TechnicianResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(TechnicianResponse.From(await _technicianService.GetAsync(id, cancellationToken)));

    /// <summary>
    /// Adds a technician: creates their Technician account and profile, with Monday–Friday 08:00–17:00 working hours.
    /// The response contains a temporary password that is shown only once; the technician must change it when they
    /// first sign in.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<CreatedTechnicianResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreatedTechnicianResponse>> Create(
        CreateTechnicianRequest request, CancellationToken cancellationToken)
    {
        var result = await _technicianService.CreateAsync(request.ToCommand(), User.GetUserId(), cancellationToken);

        Response.Headers.CacheControl = "no-store";
        return CreatedAtAction(
            nameof(Get),
            new { id = result.Technician.Id },
            new CreatedTechnicianResponse(TechnicianResponse.From(result.Technician), result.TemporaryPassword.Value));
    }

    /// <summary>Changes the technician's name and phone.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<TechnicianResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TechnicianResponse>> Update(
        Guid id, UpdateTechnicianRequest request, CancellationToken cancellationToken) =>
        Ok(TechnicianResponse.From(
            await _technicianService.UpdateDetailsAsync(id, request.ToCommand(), User.GetUserId(), cancellationToken)));

    /// <summary>Replaces the technician's skills (the service categories they are qualified for).</summary>
    [HttpPut("{id:guid}/skills")]
    [ProducesResponseType<TechnicianResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TechnicianResponse>> SetSkills(
        Guid id, SetTechnicianSkillsRequest request, CancellationToken cancellationToken) =>
        Ok(TechnicianResponse.From(
            await _technicianService.SetSkillsAsync(id, request.ToCommand(), User.GetUserId(), cancellationToken)));

    /// <summary>Replaces the technician's weekly working hours (one block per weekday, New Zealand time).</summary>
    [HttpPut("{id:guid}/working-hours")]
    [ProducesResponseType<TechnicianResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TechnicianResponse>> SetWorkingHours(
        Guid id, SetWorkingHoursRequest request, CancellationToken cancellationToken) =>
        Ok(TechnicianResponse.From(
            await _technicianService.SetWorkingHoursAsync(id, request.ToCommand(), User.GetUserId(), cancellationToken)));

    [HttpPost("{id:guid}/time-off")]
    [ProducesResponseType<TimeOffResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TimeOffResponse>> AddTimeOff(
        Guid id, AddTimeOffRequest request, CancellationToken cancellationToken)
    {
        var timeOff = await _technicianService.AddTimeOffAsync(id, request.ToCommand(), User.GetUserId(), cancellationToken);

        // Time off has no endpoint of its own; it is listed on the technician.
        return CreatedAtAction(nameof(Get), new { id }, TimeOffResponse.From(timeOff));
    }

    [HttpDelete("{id:guid}/time-off/{timeOffId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveTimeOff(Guid id, Guid timeOffId, CancellationToken cancellationToken)
    {
        await _technicianService.RemoveTimeOffAsync(id, timeOffId, User.GetUserId(), cancellationToken);

        return NoContent();
    }

    /// <summary>Deactivates the technician: they can't sign in, and their existing sessions end within five minutes.</summary>
    [HttpPost("{id:guid}/deactivate")]
    [ProducesResponseType<TechnicianResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TechnicianResponse>> Deactivate(Guid id, CancellationToken cancellationToken) =>
        Ok(TechnicianResponse.From(await _technicianService.DeactivateAsync(id, User.GetUserId(), cancellationToken)));

    /// <summary>Reactivates the technician; they sign in with their existing password.</summary>
    [HttpPost("{id:guid}/reactivate")]
    [ProducesResponseType<TechnicianResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TechnicianResponse>> Reactivate(Guid id, CancellationToken cancellationToken) =>
        Ok(TechnicianResponse.From(await _technicianService.ReactivateAsync(id, User.GetUserId(), cancellationToken)));

    /// <summary>
    /// Issues a new temporary password to an active technician, shown only once. Clears any lockout and ends the
    /// technician's existing sessions within five minutes; they must change the password when they next sign in.
    /// </summary>
    [HttpPost("{id:guid}/temporary-password")]
    [ProducesResponseType<TemporaryPasswordResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TemporaryPasswordResponse>> IssueTemporaryPassword(Guid id, CancellationToken cancellationToken)
    {
        var temporaryPassword = await _technicianService.IssueTemporaryPasswordAsync(id, User.GetUserId(), cancellationToken);

        Response.Headers.CacheControl = "no-store";
        return Ok(new TemporaryPasswordResponse(temporaryPassword.Value));
    }
}
