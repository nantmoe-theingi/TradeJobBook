using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradeJobbook.Api.Authentication;
using TradeJobbook.Api.Models.Scheduling;
using TradeJobbook.Api.Uploads;
using TradeJobbook.Application.Scheduling;
using TradeJobbook.Application.ServiceRequests;
using TradeJobbook.Application.WorkOrders;
using TradeJobbook.Domain.WorkOrders;

namespace TradeJobbook.Api.Controllers;

/// <summary>
/// The signed-in technician's own visits (My jobs), and the work they do on the current one (Scenario 3): start the job,
/// record labour, materials and notes, and complete it or mark it as needing another visit. Only their own visits;
/// anyone else's returns 404. Responses hold customers' contact details, so they are never cached.
/// </summary>
/// <remarks>
/// Every action returns the visit as it now stands. A visit that is no longer current, an action the job's status
/// doesn't allow, an action before the appointment's start time, or changing someone else's record returns 409.
/// </remarks>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.TechnicianOnly)]
[Route("api/me/appointments")]
public sealed class MyAppointmentsController : ControllerBase
{
    private readonly MyJobsService _myJobsService;
    private readonly JobWorkService _jobWorkService;

    public MyAppointmentsController(MyJobsService myJobsService, JobWorkService jobWorkService)
    {
        _myJobsService = myJobsService;
        _jobWorkService = jobWorkService;
    }

    /// <summary>
    /// Scheduled and completed visits starting on New Zealand days from to (yyyy-MM-dd, inclusive), earliest first.
    /// Defaults to today and the next 13 days; at most 31 days.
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

    /// <summary>One of the technician's visits with its labour, materials and notes; 404 for anyone else's.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<MyJobDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ActionResult<MyJobDetailsResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        DetailsAsync(id, cancellationToken);

    /// <summary>Starts the job (Scheduled → In progress), at or after the appointment's start time.</summary>
    [HttpPost("{id:guid}/start")]
    [ProducesResponseType<MyJobDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ActionResult<MyJobDetailsResponse>> Start(Guid id, CancellationToken cancellationToken) =>
        ActAsync(id, () => _jobWorkService.StartAsync(User.GetUserId(), id, cancellationToken), cancellationToken);

    /// <summary>
    /// The job needs another visit (Scheduled or In progress → On hold), at or after the appointment's start time, with a
    /// reason. The visit is completed; the office schedules the next one.
    /// </summary>
    [HttpPost("{id:guid}/needs-another-visit")]
    [ProducesResponseType<MyJobDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ActionResult<MyJobDetailsResponse>> NeedsAnotherVisit(
        Guid id, NeedsAnotherVisitRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, () => _jobWorkService.MarkNeedsAnotherVisitAsync(User.GetUserId(), id, request.Reason, cancellationToken), cancellationToken);

    /// <summary>Completes the job (In progress → Completed) with a summary; needs at least one labour entry.</summary>
    [HttpPost("{id:guid}/complete")]
    [ProducesResponseType<MyJobDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ActionResult<MyJobDetailsResponse>> Complete(Guid id, CompleteJobRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, () => _jobWorkService.CompleteAsync(User.GetUserId(), id, request.Summary, cancellationToken), cancellationToken);

    [HttpPost("{id:guid}/labour")]
    [ProducesResponseType<MyJobDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ActionResult<MyJobDetailsResponse>> AddLabour(Guid id, LabourRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, () => _jobWorkService.AddLabourAsync(User.GetUserId(), id, request.ToInput(), cancellationToken), cancellationToken);

    [HttpPut("{id:guid}/labour/{labourEntryId:guid}")]
    [ProducesResponseType<MyJobDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ActionResult<MyJobDetailsResponse>> ChangeLabour(
        Guid id, Guid labourEntryId, LabourRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, () => _jobWorkService.ChangeLabourAsync(User.GetUserId(), id, labourEntryId, request.ToInput(), cancellationToken), cancellationToken);

    [HttpDelete("{id:guid}/labour/{labourEntryId:guid}")]
    [ProducesResponseType<MyJobDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ActionResult<MyJobDetailsResponse>> DeleteLabour(Guid id, Guid labourEntryId, CancellationToken cancellationToken) =>
        ActAsync(id, () => _jobWorkService.DeleteLabourAsync(User.GetUserId(), id, labourEntryId, cancellationToken), cancellationToken);

    [HttpPost("{id:guid}/materials")]
    [ProducesResponseType<MyJobDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ActionResult<MyJobDetailsResponse>> AddMaterial(Guid id, MaterialRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, () => _jobWorkService.AddMaterialAsync(User.GetUserId(), id, request.ToInput(), cancellationToken), cancellationToken);

    [HttpPut("{id:guid}/materials/{materialUsageId:guid}")]
    [ProducesResponseType<MyJobDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ActionResult<MyJobDetailsResponse>> ChangeMaterial(
        Guid id, Guid materialUsageId, MaterialRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, () => _jobWorkService.ChangeMaterialAsync(User.GetUserId(), id, materialUsageId, request.ToInput(), cancellationToken), cancellationToken);

    [HttpDelete("{id:guid}/materials/{materialUsageId:guid}")]
    [ProducesResponseType<MyJobDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ActionResult<MyJobDetailsResponse>> DeleteMaterial(Guid id, Guid materialUsageId, CancellationToken cancellationToken) =>
        ActAsync(id, () => _jobWorkService.DeleteMaterialAsync(User.GetUserId(), id, materialUsageId, cancellationToken), cancellationToken);

    /// <summary>Adds a note. Notes are append-only: there is no endpoint to change or delete one.</summary>
    [HttpPost("{id:guid}/notes")]
    [ProducesResponseType<MyJobDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ActionResult<MyJobDetailsResponse>> AddNote(Guid id, NoteRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, () => _jobWorkService.AddNoteAsync(User.GetUserId(), id, request.Text, cancellationToken), cancellationToken);

    // Room for the most photos one upload allows at the largest size, plus 1 MB for the caption and multipart framing.
    private const long MaxPhotoUploadBytes = JobPhotosForm.MaxPhotosPerUpload * JobAttachment.MaxFileSizeBytes + 1024 * 1024;

    /// <summary>
    /// Adds one to ten photos (JPEG, PNG or HEIC, up to 10 MB each; at most 20 per work order) while the job is in
    /// progress. Each file's content is checked before anything is stored.
    /// </summary>
    [HttpPost("{id:guid}/photos")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxPhotoUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxPhotoUploadBytes)]
    [ProducesResponseType<MyJobDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MyJobDetailsResponse>> AddPhotos(
        Guid id, [FromForm] JobPhotosForm form, CancellationToken cancellationToken)
    {
        var uploadError = form.Photos.Count > JobPhotosForm.MaxPhotosPerUpload
            ? $"Add at most {JobPhotosForm.MaxPhotosPerUpload} photos at a time."
            : await PhotoUploadValidator.ValidateFilesAsync(form.Photos, cancellationToken);

        if (uploadError is not null)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "The request is invalid.", detail: uploadError);
        }

        var openedStreams = new List<Stream>();
        try
        {
            var photos = new List<AttachmentInput>();
            foreach (var photo in form.Photos)
            {
                var stream = photo.OpenReadStream();
                openedStreams.Add(stream);
                photos.Add(new AttachmentInput(PhotoUploadValidator.GetDisplayFileName(photo), photo.ContentType, photo.Length, stream));
            }

            await _jobWorkService.AddPhotosAsync(User.GetUserId(), id, photos, form.Caption, cancellationToken);
        }
        finally
        {
            foreach (var stream in openedStreams)
            {
                await stream.DisposeAsync();
            }
        }

        return await DetailsAsync(id, cancellationToken);
    }

    /// <summary>Changes the caption of one of the technician's own photos while the job is in progress.</summary>
    [HttpPut("{id:guid}/photos/{photoId:guid}")]
    [ProducesResponseType<MyJobDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ActionResult<MyJobDetailsResponse>> ChangePhotoCaption(
        Guid id, Guid photoId, PhotoCaptionRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, () => _jobWorkService.ChangePhotoCaptionAsync(User.GetUserId(), id, photoId, request.Caption, cancellationToken), cancellationToken);

    /// <summary>Deletes one of the technician's own photos while the job is in progress.</summary>
    [HttpDelete("{id:guid}/photos/{photoId:guid}")]
    [ProducesResponseType<MyJobDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ActionResult<MyJobDetailsResponse>> DeletePhoto(Guid id, Guid photoId, CancellationToken cancellationToken) =>
        ActAsync(id, () => _jobWorkService.DeletePhotoAsync(User.GetUserId(), id, photoId, cancellationToken), cancellationToken);

    /// <summary>
    /// One of the job's photos, for display: any photo on the technician's current visit, or one added up to the end of
    /// their completed visit. Never cached.
    /// </summary>
    [HttpGet("{id:guid}/photos/{photoId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPhoto(Guid id, Guid photoId, CancellationToken cancellationToken) =>
        this.InlinePhoto(await _myJobsService.OpenPhotoAsync(User.GetUserId(), id, photoId, cancellationToken));

    /// <summary>Runs an action, then returns the visit as it now stands.</summary>
    private async Task<ActionResult<MyJobDetailsResponse>> ActAsync(Guid id, Func<Task> action, CancellationToken cancellationToken)
    {
        await action();
        return await DetailsAsync(id, cancellationToken);
    }

    private async Task<ActionResult<MyJobDetailsResponse>> DetailsAsync(Guid id, CancellationToken cancellationToken)
    {
        var details = await _myJobsService.GetAsync(User.GetUserId(), id, cancellationToken);

        Response.Headers.CacheControl = "private, no-store";
        return Ok(MyJobDetailsResponse.From(details));
    }
}
