namespace TradeJobbook.Domain.Scheduling;

public enum AppointmentStatus
{
    Scheduled = 1,
    Cancelled = 2,

    /// <summary>The visit happened: the job was completed, or it needs another visit (see <see cref="AppointmentOutcome"/>).</summary>
    Completed = 3
}

/// <summary>How a completed appointment ended.</summary>
public enum AppointmentOutcome
{
    JobCompleted = 1,

    /// <summary>The job couldn't be finished on this visit (for example no access, or a part on order).</summary>
    NeedsAnotherVisit = 2
}
