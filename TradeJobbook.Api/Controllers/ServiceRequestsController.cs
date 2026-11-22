using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using TradeJobbook.Api.Authentication;
using TradeJobbook.Api.Models.ServiceRequests;
using TradeJobbook.Api.Models.WorkOrders;
using TradeJobbook.Api.Uploads;
using TradeJobbook.Application.ServiceRequests;
using TradeJobbook.Application.WorkOrders;
using TradeJobbook.Domain.ServiceRequests;

namespace TradeJobbook.Api.Controllers;

[ApiController]
[Authorize(Policy = AuthorizationPolicies.ManageServiceRequests)]
[Route("api/service-requests")]
public sealed class ServiceRequestsController : ControllerBase
{
    // Room for the maximum number of maximum-size photos, plus 1 MB for form fields and multipart boundaries/headers.
    private const long MaxRequestBodyBytes =
        ServiceRequest.MaxAttachments * ServiceRequestAttachment.MaxFileSizeBytes + 1024 * 1024;

    private readonly ServiceRequestService _serviceRequestService;
    private readonly ServiceRequestReviewService _reviewService;
    private readonly WorkOrderService _workOrderService;

    public ServiceRequestsController(
        ServiceRequestService serviceRequestService,
        ServiceRequestReviewService reviewService,
        WorkOrderService workOrderService)
    {
        _serviceRequestService = serviceRequestService;
        _reviewService = reviewService;
        _workOrderService = workOrderService;
    }

    /// <summary>The request inbox: the 200 most recent requests, newest first; optionally only one status (New, Reviewed or Converted).</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ServiceRequestSummaryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<ServiceRequestSummaryResponse>>> List(
        [FromQuery] ServiceRequestStatus? status, CancellationToken cancellationToken)
    {
        var requests = await _reviewService.ListAsync(status, cancellationToken);

        return Ok(requests.Select(ServiceRequestSummaryResponse.From).ToList());
    }

    /// <summary>A request with its customer, property, photos, and review and conversion details.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ServiceRequestDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServiceRequestDetailsResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(ServiceRequestDetailsResponse.From(await _reviewService.GetAsync(id, cancellationToken)));

    /// <summary>One of the request's photos, for display in the browser. Never cached, as photos show customers' homes.</summary>
    [HttpGet("{id:guid}/attachments/{attachmentId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAttachment(Guid id, Guid attachmentId, CancellationToken cancellationToken)
    {
        var download = await _reviewService.OpenAttachmentAsync(id, attachmentId, cancellationToken);

        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        var disposition = new ContentDispositionHeaderValue("inline");
        disposition.SetHttpFileName(download.FileName);
        Response.Headers.ContentDisposition = disposition.ToString();

        // The stream is disposed by the framework once the response is sent.
        return File(download.Content, download.ContentType);
    }

    /// <summary>Marks a New request as reviewed, with an optional note. A request that isn't New returns 409.</summary>
    [HttpPost("{id:guid}/review")]
    [ProducesResponseType<ServiceRequestDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ServiceRequestDetailsResponse>> Review(
        Guid id, ReviewServiceRequestRequest? request, CancellationToken cancellationToken) =>
        Ok(ServiceRequestDetailsResponse.From(
            await _reviewService.ReviewAsync(id, request?.Note, User.GetUserId(), cancellationToken)));

    /// <summary>
    /// Converts a Reviewed request into a Draft work order, optionally correcting the job details on the work order.
    /// The request itself is never changed apart from becoming Converted. A request that isn't Reviewed returns 409.
    /// </summary>
    [HttpPost("{id:guid}/convert")]
    [Authorize(Policy = AuthorizationPolicies.ManageWorkOrders)]
    [ProducesResponseType<WorkOrderResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderResponse>> Convert(
        Guid id, ConvertServiceRequestRequest? request, CancellationToken cancellationToken)
    {
        var command = request?.ToCommand() ?? new ConvertServiceRequestCommand(null, null, null, null, null, null);
        var workOrder = await _workOrderService.ConvertAsync(id, command, User.GetUserId(), cancellationToken);

        return CreatedAtAction(
            nameof(WorkOrdersController.Get), "WorkOrders", new { id = workOrder.Id }, WorkOrderResponse.From(workOrder));
    }

    /// <summary>
    /// Creates a service request (Scenario 1) with up to 10 JPEG, PNG, or HEIC photos of up to 10 MB each.
    /// </summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBodyBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBodyBytes)]
    [ProducesResponseType<ServiceRequestResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServiceRequestResponse>> Create(
        [FromForm] CreateServiceRequestForm form,
        CancellationToken cancellationToken)
    {
        // Reject bad uploads before anything is looked up or stored.
        var uploadError = await PhotoUploadValidator.ValidateAsync(form.Photos, cancellationToken);

        if (uploadError is not null)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "The request is invalid.", detail: uploadError);
        }

        var openedStreams = new List<Stream>();

        try
        {
            var attachments = new List<AttachmentInput>();

            foreach (var photo in form.Photos)
            {
                var stream = photo.OpenReadStream();
                openedStreams.Add(stream);

                attachments.Add(new AttachmentInput(
                    PhotoUploadValidator.GetDisplayFileName(photo), photo.ContentType, photo.Length, stream));
            }

            var result = await _serviceRequestService.CreateAsync(form.ToCommand(attachments), cancellationToken);

            return CreatedAtAction(nameof(Get), new { id = result.Id }, ServiceRequestResponse.From(result));
        }
        finally
        {
            foreach (var stream in openedStreams)
            {
                await stream.DisposeAsync();
            }
        }
    }
}
