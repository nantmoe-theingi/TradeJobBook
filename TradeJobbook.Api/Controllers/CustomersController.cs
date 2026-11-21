using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradeJobbook.Api.Authentication;
using TradeJobbook.Api.Models.Customers;
using TradeJobbook.Application.Customers;

namespace TradeJobbook.Api.Controllers;

[ApiController]
[Authorize(Policy = AuthorizationPolicies.ManageServiceRequests)]
[Route("api/customers")]
public sealed class CustomersController : ControllerBase
{
    private readonly CustomerService _customerService;

    public CustomersController(CustomerService customerService)
    {
        _customerService = customerService;
    }

    /// <summary>
    /// Searches customers by name, company, phone, or email (case-insensitive, partial match).
    /// Returns up to 20 results; a blank search returns an empty list.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CustomerResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CustomerResponse>>> Search(
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        var results = await _customerService.SearchAsync(search ?? string.Empty, cancellationToken);

        return Ok(results.Select(CustomerResponse.From).ToList());
    }

    /// <summary>Registers a new customer.</summary>
    [HttpPost]
    [ProducesResponseType<CustomerResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CustomerResponse>> Register(
        RegisterCustomerRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _customerService.RegisterAsync(request.ToCommand(), cancellationToken);

        // No "get customer by ID" endpoint exists yet, so no Location header is returned.
        return StatusCode(StatusCodes.Status201Created, CustomerResponse.From(result));
    }
}
