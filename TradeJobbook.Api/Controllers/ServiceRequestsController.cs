using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradeJobbook.Api.Authentication;
using TradeJobbook.Api.Models.ServiceRequests;
using TradeJobbook.Api.Uploads;
using TradeJobbook.Application.ServiceRequests;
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

    public ServiceRequestsController(ServiceRequestService serviceRequestService)
    {
        _serviceRequestService = serviceRequestService;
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

            // No "get service request by ID" endpoint exists yet, so no Location header is returned.
            return StatusCode(StatusCodes.Status201Created, ServiceRequestResponse.From(result));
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
