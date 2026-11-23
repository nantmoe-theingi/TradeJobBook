using System.ComponentModel.DataAnnotations;
using TradeJobbook.Application.Scheduling;
using TradeJobbook.Application.WorkOrders;

namespace TradeJobbook.Api.Models.Scheduling;

/// <summary>A technician's visits for a run of New Zealand days (from and to inclusive), earliest first.</summary>
public sealed record MyJobsResponse(DateOnly From, DateOnly To, IReadOnlyList<MyJobResponse> Jobs)
{
    // Named Create because From and To are the period's properties.
    public static MyJobsResponse Create(MyJobs jobs) => new(jobs.From, jobs.To, jobs.Jobs.Select(MyJobResponse.From).ToList());
}

/// <summary>
/// One of the technician's own visits: when, where, who to contact, the job, and where the job stands. Times are UTC.
/// The customer's email address isn't included. AppointmentStatus is Scheduled or Completed; Outcome (JobCompleted or
/// NeedsAnotherVisit) is set once the visit is completed. On a completed visit, WorkOrderStatus shows the job as that
/// visit left it, never what happened afterwards.
/// </summary>
public record MyJobResponse(
    Guid AppointmentId,
    string WorkOrderReferenceNumber,
    DateTime StartUtc,
    DateTime EndUtc,
    string Title,
    string Description,
    string Priority,
    string TradeTypeName,
    string ServiceCategoryName,
    string CustomerName,
    string? CustomerPhone,
    string PropertyAddress,
    string? AccessNotes,
    string AppointmentStatus,
    string? Outcome,
    string? OutcomeReason,
    string WorkOrderStatus,
    string? CompletionSummary)
{
    public static MyJobResponse From(MyJob job) => new(
        job.AppointmentId,
        job.WorkOrderReferenceNumber,
        job.StartUtc,
        job.EndUtc,
        job.Title,
        job.Description,
        job.Priority.ToString(),
        job.TradeTypeName,
        job.ServiceCategoryName,
        job.CustomerName,
        job.CustomerPhone,
        job.PropertyAddress,
        job.AccessNotes,
        job.AppointmentStatus.ToString(),
        job.Outcome?.ToString(),
        job.OutcomeReason,
        job.WorkOrderStatus.ToString(),
        job.CompletionSummary);
}

/// <summary>
/// A visit with the labour, materials and notes the technician may see on it: every record on the current visit, or
/// those created up to a completed visit's end. IsOwn marks records the technician recorded (and so may change).
/// </summary>
public sealed record MyJobDetailsResponse : MyJobResponse
{
    private MyJobDetailsResponse(MyJobResponse job) : base(job)
    {
    }

    public IReadOnlyList<LabourRecordResponse> Labour { get; private init; } = [];
    public IReadOnlyList<MaterialRecordResponse> Materials { get; private init; } = [];
    public IReadOnlyList<NoteRecordResponse> Notes { get; private init; } = [];

    /// <summary>Photo details; each file is at GET /api/me/appointments/{id}/photos/{photoId}.</summary>
    public IReadOnlyList<PhotoRecordResponse> Photos { get; private init; } = [];

    public static MyJobDetailsResponse From(MyJobDetails details) => new(MyJobResponse.From(details.Job))
    {
        Labour = details.Labour
            .Select(l => new LabourRecordResponse(l.Id, l.AppointmentId, l.StartUtc, l.EndUtc, l.Note, l.RecordedByName, l.CreatedAtUtc, l.IsOwn))
            .ToList(),
        Materials = details.Materials
            .Select(m => new MaterialRecordResponse(m.Id, m.AppointmentId, m.Description, m.Quantity, m.Unit, m.RecordedByName, m.CreatedAtUtc, m.IsOwn))
            .ToList(),
        Notes = details.Notes
            .Select(n => new NoteRecordResponse(n.Id, n.AppointmentId, n.Text, n.RecordedByName, n.CreatedAtUtc))
            .ToList(),
        Photos = details.Photos
            .Select(p => new PhotoRecordResponse(
                p.Id, p.AppointmentId, p.OriginalFileName, p.ContentType, p.FileSizeBytes, p.Caption, p.RecordedByName, p.CreatedAtUtc, p.IsOwn))
            .ToList(),
    };
}

public sealed record LabourRecordResponse(
    Guid Id, Guid AppointmentId, DateTime StartUtc, DateTime EndUtc, string? Note, string RecordedByName, DateTime CreatedAtUtc, bool IsOwn);

public sealed record MaterialRecordResponse(
    Guid Id, Guid AppointmentId, string Description, decimal Quantity, string Unit, string RecordedByName, DateTime CreatedAtUtc, bool IsOwn);

/// <summary>Notes are append-only, so none can be changed.</summary>
public sealed record NoteRecordResponse(Guid Id, Guid AppointmentId, string Text, string RecordedByName, DateTime CreatedAtUtc);

/// <summary>A job photo's details. The storage path is never returned.</summary>
public sealed record PhotoRecordResponse(
    Guid Id, Guid AppointmentId, string OriginalFileName, string ContentType, long FileSizeBytes, string? Caption,
    string RecordedByName, DateTime CreatedAtUtc, bool IsOwn);

/// <summary>
/// multipart/form-data body for adding job photos: one to ten "photos" file parts (JPEG, PNG or HEIC, up to 10 MB each)
/// and an optional "caption" (up to 200 characters) given to each.
/// </summary>
public sealed class JobPhotosForm
{
    public const int MaxPhotosPerUpload = 10;

    public List<IFormFile> Photos { get; set; } = [];

    public string? Caption { get; set; }
}

/// <summary>Request body for changing a photo's caption; a blank caption removes it.</summary>
public sealed record PhotoCaptionRequest(string? Caption);

/// <summary>Request body for "Needs another visit": the reason is required (up to 500 characters).</summary>
public sealed record NeedsAnotherVisitRequest(string? Reason);

/// <summary>Request body for completing a job: what was done (required, up to 4,000 characters).</summary>
public sealed record CompleteJobRequest(string? Summary);

/// <summary>A labour entry: start and end with their UTC offset, and an optional note (up to 500 characters).</summary>
public sealed record LabourRequest([Required] DateTimeOffset? Start, [Required] DateTimeOffset? End, string? Note)
{
    public LabourInput ToInput() => new(Start!.Value.UtcDateTime, End!.Value.UtcDateTime, Note);
}

/// <summary>A material used: description (up to 200 characters), quantity (above 0, up to 2 decimals) and unit (e.g. "m").</summary>
public sealed record MaterialRequest(string? Description, [Required] decimal? Quantity, string? Unit)
{
    public MaterialInput ToInput() => new(Description ?? string.Empty, Quantity!.Value, Unit ?? string.Empty);
}

/// <summary>A note (up to 2,000 characters). Notes can't be changed afterwards.</summary>
public sealed record NoteRequest(string? Text);
