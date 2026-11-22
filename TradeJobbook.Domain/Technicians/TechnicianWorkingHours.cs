namespace TradeJobbook.Domain.Technicians;

/// <summary>
/// A technician's working hours on one weekday, in New Zealand time. At most one block per weekday;
/// a weekday without a block is a day off. Managed through <see cref="Technician.SetWorkingHours"/>.
/// </summary>
public sealed class TechnicianWorkingHours
{
    public Guid TechnicianId { get; private set; }
    public DayOfWeek DayOfWeek { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }

    // Required by Entity Framework Core when loading from the database.
    private TechnicianWorkingHours()
    {
    }

    internal TechnicianWorkingHours(Guid technicianId, WorkingHoursBlock block)
    {
        TechnicianId = technicianId;
        DayOfWeek = block.DayOfWeek;
        StartTime = block.StartTime;
        EndTime = block.EndTime;
    }

    public WorkingHoursBlock ToBlock() => new(DayOfWeek, StartTime, EndTime);

    internal void ChangeTimes(TimeOnly startTime, TimeOnly endTime)
    {
        StartTime = startTime;
        EndTime = endTime;
    }
}

/// <summary>Working hours for one weekday, as supplied when setting a technician's hours.</summary>
public sealed record WorkingHoursBlock(DayOfWeek DayOfWeek, TimeOnly StartTime, TimeOnly EndTime);
