using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.WorkOrders;

/// <summary>
/// A note about the work. Append-only: a note is never changed or deleted, so a correction is added as a new note.
/// Recorded through <see cref="WorkOrder.AddNote"/>.
/// </summary>
public sealed class JobNote
{
    public const int TextMaxLength = 2000;

    public Guid Id { get; private set; }
    public Guid WorkOrderId { get; private set; }

    /// <summary>The visit during which this was recorded.</summary>
    public Guid AppointmentId { get; private set; }

    public string Text { get; private set; } = null!;
    public Guid CreatedByUserId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    // Required by Entity Framework Core when loading from the database.
    private JobNote()
    {
    }

    internal static JobNote Create(Guid workOrderId, Guid appointmentId, string text, Guid createdByUserId, DateTime utcNow)
    {
        return new JobNote
        {
            Id = Guid.NewGuid(),
            WorkOrderId = Guard.NotEmpty(workOrderId, "Work order"),
            AppointmentId = Guard.NotEmpty(appointmentId, "Appointment"),
            Text = Guard.Required(text, TextMaxLength, "Note"),
            CreatedByUserId = Guard.NotEmpty(createdByUserId, "Recorded by"),
            CreatedAtUtc = Guard.Utc(utcNow, nameof(utcNow))
        };
    }
}
