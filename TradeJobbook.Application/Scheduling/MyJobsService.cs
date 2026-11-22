using TradeJobbook.Application.Common;
using TradeJobbook.Application.Technicians;
using TradeJobbook.Domain.Scheduling;

namespace TradeJobbook.Application.Scheduling;

/// <summary>
/// Scenario 2: a technician sees their own scheduled appointments (read-only), with what they need to do the job:
/// the customer's name and phone, the property address and access notes, and the job details.
/// Starting and completing jobs belong to Scenario 3.
/// </summary>
public sealed class MyJobsService
{
    /// <summary>Two weeks from today, when no period is given.</summary>
    public const int DefaultDays = 14;

    private readonly ITechnicianRepository _technicianRepository;
    private readonly IAppointmentRepository _appointmentRepository;
    private readonly TimeProvider _timeProvider;

    public MyJobsService(
        ITechnicianRepository technicianRepository, IAppointmentRepository appointmentRepository, TimeProvider timeProvider)
    {
        _technicianRepository = technicianRepository;
        _appointmentRepository = appointmentRepository;
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// The signed-in technician's scheduled appointments starting on New Zealand days <paramref name="from"/> to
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

        return new MyJobs(days.First, days.Last, jobs);
    }

    /// <summary>One of the signed-in technician's scheduled appointments.</summary>
    /// <exception cref="NotFoundException">
    /// No such scheduled appointment for this technician (including another technician's, which isn't revealed).
    /// </exception>
    public async Task<MyJob> GetAsync(Guid userId, Guid appointmentId, CancellationToken ct)
    {
        var technicianId = await _technicianRepository.GetIdByUserIdAsync(userId, ct);
        var job = technicianId is { } id ? await _appointmentRepository.GetJobForTechnicianAsync(id, appointmentId, ct) : null;

        return job ?? throw new NotFoundException(nameof(Appointment), appointmentId);
    }
}
