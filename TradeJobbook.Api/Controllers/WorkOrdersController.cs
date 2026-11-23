using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradeJobbook.Api.Authentication;
using TradeJobbook.Api.Models.Scheduling;
using TradeJobbook.Api.Models.WorkOrders;
using TradeJobbook.Api.Uploads;
using TradeJobbook.Application.Scheduling;
using TradeJobbook.Application.WorkOrders;
using TradeJobbook.Domain.WorkOrders;

namespace TradeJobbook.Api.Controllers;

/// <summary>
/// Work orders (Scenario 2): list, view, edit while Draft, and schedule, reschedule or cancel the appointment. Work orders are created by converting a reviewed
/// service request (POST /api/service-requests/{id}/convert). Business Owner or Administrator only.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.ManageWorkOrders)]
[Route("api/work-orders")]
public sealed class WorkOrdersController : ControllerBase
{
    private readonly WorkOrderService _workOrderService;
    private readonly SchedulingService _schedulingService;

    public WorkOrdersController(WorkOrderService workOrderService, SchedulingService schedulingService)
    {
        _workOrderService = workOrderService;
        _schedulingService = schedulingService;
    }

    /// <summary>The 200 most recent work orders, newest first; optionally only those with one status (Draft or Scheduled).</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<WorkOrderSummaryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<WorkOrderSummaryResponse>>> List(
        [FromQuery] WorkOrderStatus? status, CancellationToken cancellationToken)
    {
        var workOrders = await _workOrderService.ListAsync(status, cancellationToken);

        return Ok(workOrders.Select(WorkOrderSummaryResponse.From).ToList());
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<WorkOrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WorkOrderResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(WorkOrderResponse.From(await _workOrderService.GetAsync(id, cancellationToken)));

    /// <summary>
    /// Edits a Draft work order's trade type, category, priority, title, description and estimated duration. The
    /// original service request is not changed. A Scheduled work order can't be edited: cancel the appointment first.
    /// </summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<WorkOrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderResponse>> Edit(
        Guid id, EditWorkOrderRequest request, CancellationToken cancellationToken) =>
        Ok(WorkOrderResponse.From(
            await _workOrderService.EditAsync(id, request.ToCommand(), User.GetUserId(), cancellationToken)));

    /// <summary>One of the work order's job photos, for display in the browser. Never cached.</summary>
    [HttpGet("{id:guid}/photos/{photoId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPhoto(Guid id, Guid photoId, CancellationToken cancellationToken) =>
        this.InlinePhoto(await _workOrderService.OpenPhotoAsync(id, photoId, cancellationToken));

    /// <summary>
    /// Which technicians can take the work order at the proposed time, and why the others can't. Start includes its UTC
    /// offset (URL-encode "+" as %2B); leave out durationMinutes to use the work order's estimate.
    /// </summary>
    [HttpGet("{id:guid}/technician-options")]
    [ProducesResponseType<TechnicianOptionsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TechnicianOptionsResponse>> TechnicianOptions(
        Guid id, [FromQuery, Required] DateTimeOffset? start, [FromQuery] int? durationMinutes, CancellationToken cancellationToken) =>
        Ok(TechnicianOptionsResponse.From(
            await _schedulingService.GetTechnicianOptionsAsync(id, start!.Value.UtcDateTime, durationMinutes, cancellationToken)));

    /// <summary>
    /// Schedules a Draft work order with an available technician; it becomes Scheduled. Every availability rule is
    /// checked again when booking; an unavailable technician or an inactive category returns 409.
    /// </summary>
    [HttpPost("{id:guid}/appointment")]
    [ProducesResponseType<WorkOrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderResponse>> Schedule(
        Guid id, ScheduleAppointmentRequest request, CancellationToken cancellationToken) =>
        Ok(WorkOrderResponse.From(
            await _schedulingService.ScheduleAsync(id, request.ToCommand(), User.GetUserId(), cancellationToken)));

    /// <summary>
    /// Moves a Scheduled work order to a new time and/or technician. The old appointment is kept as cancelled; the work
    /// order stays Scheduled.
    /// </summary>
    [HttpPut("{id:guid}/appointment")]
    [ProducesResponseType<WorkOrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderResponse>> Reschedule(
        Guid id, RescheduleAppointmentRequest request, CancellationToken cancellationToken) =>
        Ok(WorkOrderResponse.From(
            await _schedulingService.RescheduleAsync(id, request.ToCommand(), request.Reason, User.GetUserId(), cancellationToken)));

    /// <summary>Cancels the appointment (reason required). The work order returns to Draft so it can be edited and rescheduled.</summary>
    [HttpPost("{id:guid}/appointment/cancel")]
    [ProducesResponseType<WorkOrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderResponse>> CancelAppointment(
        Guid id, CancelAppointmentRequest request, CancellationToken cancellationToken) =>
        Ok(WorkOrderResponse.From(
            await _schedulingService.CancelAppointmentAsync(id, request.Reason, User.GetUserId(), cancellationToken)));
}
