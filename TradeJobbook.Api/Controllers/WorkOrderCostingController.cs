using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradeJobbook.Api.Authentication;
using TradeJobbook.Api.Models.Costing;
using TradeJobbook.Application.Costing;

namespace TradeJobbook.Api.Controllers;

/// <summary>
/// The money figures the office enters on a work order (Scenario 4): the customer charge, a unit cost on each material
/// line, and travel and other costs. Business Owner or Administrator; Technicians get 403. Changes are allowed only on
/// Completed work orders (409 otherwise), and each returns the updated costing. Cost rates, labour cost and profit are
/// never part of these responses.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.ManageWorkOrders)]
[Route("api/work-orders/{workOrderId:guid}/costing")]
public sealed class WorkOrderCostingController : ControllerBase
{
    private readonly JobCostingService _jobCostingService;

    public WorkOrderCostingController(JobCostingService jobCostingService)
    {
        _jobCostingService = jobCostingService;
    }

    [HttpGet]
    [ProducesResponseType<WorkOrderCostingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WorkOrderCostingResponse>> Get(Guid workOrderId, CancellationToken cancellationToken) =>
        Ok(WorkOrderCostingResponse.From(await _jobCostingService.GetAsync(workOrderId, cancellationToken)));

    [HttpPut("customer-charge")]
    [ProducesResponseType<WorkOrderCostingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderCostingResponse>> SetCustomerCharge(
        Guid workOrderId, SetCustomerChargeRequest request, CancellationToken cancellationToken) =>
        Ok(WorkOrderCostingResponse.From(await _jobCostingService.SetCustomerChargeAsync(
            workOrderId, request.Amount!.Value, User.GetUserId(), cancellationToken)));

    [HttpPut("materials/{materialUsageId:guid}")]
    [ProducesResponseType<WorkOrderCostingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderCostingResponse>> SetMaterialUnitCost(
        Guid workOrderId, Guid materialUsageId, SetUnitCostRequest request, CancellationToken cancellationToken) =>
        Ok(WorkOrderCostingResponse.From(await _jobCostingService.SetMaterialUnitCostAsync(
            workOrderId, materialUsageId, request.UnitCost!.Value, User.GetUserId(), cancellationToken)));

    /// <summary>Adds a travel or other cost; at most 50 per work order.</summary>
    [HttpPost("costs")]
    [ProducesResponseType<WorkOrderCostingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderCostingResponse>> AddCost(
        Guid workOrderId, JobCostRequest request, CancellationToken cancellationToken) =>
        Ok(WorkOrderCostingResponse.From(await _jobCostingService.AddCostAsync(
            workOrderId, request.ToInput(), User.GetUserId(), cancellationToken)));

    [HttpPut("costs/{costId:guid}")]
    [ProducesResponseType<WorkOrderCostingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderCostingResponse>> ChangeCost(
        Guid workOrderId, Guid costId, JobCostRequest request, CancellationToken cancellationToken) =>
        Ok(WorkOrderCostingResponse.From(await _jobCostingService.ChangeCostAsync(
            workOrderId, costId, request.ToInput(), User.GetUserId(), cancellationToken)));

    [HttpDelete("costs/{costId:guid}")]
    [ProducesResponseType<WorkOrderCostingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderCostingResponse>> DeleteCost(
        Guid workOrderId, Guid costId, CancellationToken cancellationToken) =>
        Ok(WorkOrderCostingResponse.From(await _jobCostingService.DeleteCostAsync(
            workOrderId, costId, User.GetUserId(), cancellationToken)));
}
