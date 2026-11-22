using TradeJobbook.Application.Scheduling;

namespace TradeJobbook.Api.Models.Scheduling;

/// <summary>A technician's jobs for a run of New Zealand days (from and to inclusive), earliest first.</summary>
public sealed record MyJobsResponse(DateOnly From, DateOnly To, IReadOnlyList<MyJobResponse> Jobs)
{
    // Named Create because From and To are the period's properties.
    public static MyJobsResponse Create(MyJobs jobs) => new(jobs.From, jobs.To, jobs.Jobs.Select(MyJobResponse.From).ToList());
}

/// <summary>
/// One of the technician's own scheduled appointments: when, where, who to contact, and the job. Times are UTC.
/// The customer's email address isn't included.
/// </summary>
public sealed record MyJobResponse(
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
    string? AccessNotes)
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
        job.AccessNotes);
}
