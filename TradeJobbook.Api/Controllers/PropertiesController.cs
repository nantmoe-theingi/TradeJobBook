using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradeJobbook.Api.Authentication;
using TradeJobbook.Api.Models.Properties;
using TradeJobbook.Application.Properties;

namespace TradeJobbook.Api.Controllers;

/// <summary>
/// Properties are nested under their customer, matching the rule that each property belongs to one customer.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.ManageServiceRequests)]
[Route("api/customers/{customerId:guid}/properties")]
public sealed class PropertiesController : ControllerBase
{
    private readonly PropertyService _propertyService;

    public PropertiesController(PropertyService propertyService)
    {
        _propertyService = propertyService;
    }

    /// <summary>Lists the customer's properties. An unknown customer returns an empty list.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PropertyResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PropertyResponse>>> List(
        Guid customerId,
        CancellationToken cancellationToken)
    {
        var results = await _propertyService.ListByCustomerAsync(customerId, cancellationToken);

        return Ok(results.Select(PropertyResponse.From).ToList());
    }

    /// <summary>Registers a property for the customer.</summary>
    [HttpPost]
    [ProducesResponseType<PropertyResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PropertyResponse>> Register(
        Guid customerId,
        RegisterPropertyRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _propertyService.RegisterAsync(request.ToCommand(customerId), cancellationToken);

        // No "get property by ID" endpoint exists yet, so no Location header is returned.
        return StatusCode(StatusCodes.Status201Created, PropertyResponse.From(result));
    }
}
