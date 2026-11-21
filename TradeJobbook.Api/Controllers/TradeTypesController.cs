using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradeJobbook.Api.Models.Trades;
using TradeJobbook.Application.Trades;

namespace TradeJobbook.Api.Controllers;

/// <summary>
/// Read-only selection lists for creating a service request.
/// </summary>
[ApiController]
[Authorize] // Any signed-in user, including technicians.
[Route("api/trade-types")]
public sealed class TradeTypesController : ControllerBase
{
    private readonly TradeCatalogService _tradeCatalogService;

    public TradeTypesController(TradeCatalogService tradeCatalogService)
    {
        _tradeCatalogService = tradeCatalogService;
    }

    /// <summary>Lists active trade types, sorted by name.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TradeTypeResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TradeTypeResponse>>> ListActive(CancellationToken cancellationToken)
    {
        var results = await _tradeCatalogService.ListActiveTradeTypesAsync(cancellationToken);

        return Ok(results.Select(TradeTypeResponse.From).ToList());
    }

    /// <summary>
    /// Lists active service categories for a trade type, sorted by name.
    /// Returns an empty list if the trade type is unknown or inactive.
    /// </summary>
    [HttpGet("{tradeTypeId:guid}/service-categories")]
    [ProducesResponseType<IReadOnlyList<ServiceCategoryResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ServiceCategoryResponse>>> ListActiveCategories(
        Guid tradeTypeId,
        CancellationToken cancellationToken)
    {
        var results = await _tradeCatalogService.ListActiveCategoriesAsync(tradeTypeId, cancellationToken);

        return Ok(results.Select(ServiceCategoryResponse.From).ToList());
    }
}
