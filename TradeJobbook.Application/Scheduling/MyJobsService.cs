using TradeJobbook.Application.Common;
using TradeJobbook.Application.Technicians;
using TradeJobbook.Application.WorkOrders;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.WorkOrders;

namespace TradeJobbook.Application.Scheduling;

/// <summary>
/// A technician's own visits (My jobs): scheduled ones, with what they need to do the job (the customer's name and
/// phone, the property address and access notes, and the job details), and their completed ones, read-only.
/// The actions on a job are in <see cref="WorkOrders.JobWorkService"/>.
/// </summary>
/// <remarks>
/// On a completed visit the technician sees the job only as that visit left it: its outcome, and the records created
/// up to the visit's completion. Nothing from later visits is shown (Scenario 3 decision F).
/// </remarks>
public sealed class MyJobsService
{
    /// <summary>Two weeks from today, when no period is given.</summary>
    public const int DefaultDays = 14;

    private readonly ITechnicianRepository _technicianRepository;
    private readonly IAppointmentRepository _appointmentRepository;
    private readonly IWorkOrderRepository _workOrderRepository;
    private readonly TimeProvider _timeProvider;

    public MyJobsService(
        ITechnicianRepository technicianRepository,
        IAppointmentRepository appointmentRepository,
        IWorkOrderRepository workOrderRepository,
        TimeProvider timeProvider)
    {
        _technicianRepository = technicianRepository;
        _appointmentRepository = appointmentRepository;
        _workOrderRepository = workOrderRepository;
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// The signed-in technician's scheduled and completed visits starting on New Zealand days <paramref name="from"/> to
    /// <paramref name="to"/> (inclusive), earliest first. Defaults to today and the next 13 days; at most 31 days.
    /// An account without a technician profile has no jobs.
    /// </summary>
    public async Task<MyJobs> ListAsync(Guid userId, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var first = from ?? NewZealandDays.Today(_timeProvider.GetUtcNow().UtcDateTime);
        var days = NewZealandDays.Between(first, to ?? first.AddDays(DefaultDays - 1));

        var technicianId = await _technicianRepository.GetIdByUserIdAsync(userId, ct);
        var jobs = technicianId is { } id
            ? await _appointmentRepository.ListJobsForTechnicianAsync(id, days.StartUtc, days.EndUtc, ct)
            : [];

        return new MyJobs(days.First, days.Last, jobs.Select(AsThisVisitLeftIt).ToList());
    }

    /// <summary>One of the signed-in technician's visits, with the labour, materials and notes they may see on it.</summary>
    /// <exception cref="NotFoundException">
    /// No such scheduled or completed visit for this technician (including another technician's, which isn't revealed).
    /// </exception>
    public async Task<MyJobDetails> GetAsync(Guid userId, Guid appointmentId, CancellationToken ct)
    {
        var technicianId = await _technicianRepository.GetIdByUserIdAsync(userId, ct);
        var stored = technicianId is { } id ? await _appointmentRepository.GetJobForTechnicianAsync(id, appointmentId, ct) : null;
        var job = AsThisVisitLeftIt(stored ?? throw new NotFoundException(nameof(Appointment), appointmentId));

        // The current visit sees every record; a completed visit only those created up to its completion.
        var rows = await _workOrderRepository.GetJobRecordsAsync(
            job.WorkOrderId, job.AppointmentStatus == AppointmentStatus.Completed ? job.CompletedAtUtc : null, ct);

        return new MyJobDetails(
            job,
            rows.Labour.Select(r => new LabourRecord(
                r.Id, r.AppointmentId, r.Data.StartUtc, r.Data.EndUtc, r.Data.Note, r.RecordedByName, r.CreatedAtUtc,
                r.RecordedByUserId == userId)).ToList(),
            rows.Materials.Select(r => new MaterialRecord(
                r.Id, r.AppointmentId, r.Data.Description, r.Data.Quantity, r.Data.Unit, r.RecordedByName, r.CreatedAtUtc,
                r.RecordedByUserId == userId)).ToList(),
            rows.Notes.Select(r => new NoteRecord(r.Id, r.AppointmentId, r.Data, r.RecordedByName, r.CreatedAtUtc)).ToList());
    }

    /// <summary>
    /// A completed visit shows the job as that visit left it: Completed with its summary, or OnHold for "needs another
    /// visit". A scheduled (current) visit shows the job as it is now.
    /// </summary>
    internal static MyJob AsThisVisitLeftIt(MyJob job) => job.AppointmentStatus != AppointmentStatus.Completed
        ? job
        : job with
        {
            WorkOrderStatus = job.Outcome == AppointmentOutcome.JobCompleted ? WorkOrderStatus.Completed : WorkOrderStatus.OnHold,
            CompletionSummary = job.Outcome == AppointmentOutcome.JobCompleted ? job.CompletionSummary : null
        };
}
