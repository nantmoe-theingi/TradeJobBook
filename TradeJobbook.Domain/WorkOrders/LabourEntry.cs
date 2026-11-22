using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.WorkOrders;

/// <summary>
/// Time a technician spent on a work order. Recorded during a visit (appointment) while the job is in progress, through
/// <see cref="WorkOrder.AddLabour"/>; only the technician who recorded it may change or delete it.
/// </summary>
public sealed class LabourEntry
{
    public const int NoteMaxLength = 500;
    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(12);

    public Guid Id { get; private set; }
    public Guid WorkOrderId { get; private set; }

    /// <summary>The visit during which this was recorded.</summary>
    public Guid AppointmentId { get; private set; }

    /// <summary>The technician whose time this is (for labour costs in Scenario 4).</summary>
    public Guid TechnicianId { get; private set; }

    public DateTime StartUtc { get; private set; }
    public DateTime EndUtc { get; private set; }
    public string? Note { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    // Required by Entity Framework Core when loading from the database.
    private LabourEntry()
    {
    }

    public TimeSpan Duration => EndUtc - StartUtc;

    internal static LabourEntry Create(
        Guid workOrderId, Guid appointmentId, Guid technicianId, DateTime startUtc, DateTime endUtc, string? note,
        Guid createdByUserId, DateTime utcNow)
    {
        var (start, end) = ValidateTimes(startUtc, endUtc, utcNow);

        return new LabourEntry
        {
            Id = Guid.NewGuid(),
            WorkOrderId = Guard.NotEmpty(workOrderId, "Work order"),
            AppointmentId = Guard.NotEmpty(appointmentId, "Appointment"),
            TechnicianId = Guard.NotEmpty(technicianId, "Technician"),
            StartUtc = start,
            EndUtc = end,
            Note = Guard.Optional(note, NoteMaxLength, "Labour note"),
            CreatedByUserId = Guard.NotEmpty(createdByUserId, "Recorded by"),
            CreatedAtUtc = Guard.Utc(utcNow, nameof(utcNow))
        };
    }

    /// <summary>Changes the times and note. Returns what changed (for the audit record), with the old and new times.</summary>
    internal LabourEntryChange Change(DateTime startUtc, DateTime endUtc, string? note, DateTime utcNow)
    {
        var (start, end) = ValidateTimes(startUtc, endUtc, utcNow);
        var newNote = Guard.Optional(note, NoteMaxLength, "Labour note");

        var changedFields = new List<string>();
        if (start != StartUtc) changedFields.Add("Start");
        if (end != EndUtc) changedFields.Add("End");
        if (newNote != Note) changedFields.Add("Note");

        var change = new LabourEntryChange(changedFields, StartUtc, EndUtc, start, end);

        StartUtc = start;
        EndUtc = end;
        Note = newNote;

        return change;
    }

    private static (DateTime Start, DateTime End) ValidateTimes(DateTime startUtc, DateTime endUtc, DateTime utcNow)
    {
        var start = Guard.Utc(startUtc, "Labour start");
        var end = Guard.Utc(endUtc, "Labour end");
        var now = Guard.Utc(utcNow, nameof(utcNow));

        if (end <= start)
        {
            throw new DomainException("Labour must end after it starts.");
        }

        if (end > now)
        {
            throw new DomainException("Labour can't end in the future.");
        }

        if (end - start > MaxDuration)
        {
            throw new DomainException("A labour entry can be at most 12 hours long.");
        }

        return (start, end);
    }
}

/// <summary>What one change to a labour entry altered: field names, and the times before and after.</summary>
public sealed record LabourEntryChange(
    IReadOnlyList<string> ChangedFields, DateTime OldStartUtc, DateTime OldEndUtc, DateTime NewStartUtc, DateTime NewEndUtc)
{
    public bool HasChanges => ChangedFields.Count > 0;
}
