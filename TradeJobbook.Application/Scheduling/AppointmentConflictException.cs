using TradeJobbook.Domain.Scheduling;

namespace TradeJobbook.Application.Scheduling;

/// <summary>
/// Thrown when a change to a technician's profile would break their booked appointments. Nothing is changed; the
/// appointments are listed so they can be reassigned or cancelled first.
/// </summary>
public sealed class AppointmentConflictException : Exception
{
    public AppointmentConflictException(IReadOnlyList<ProfileConflict> conflicts)
        : base(conflicts.Count == 1
            ? "This change conflicts with 1 scheduled appointment. Reassign or cancel it first."
            : $"This change conflicts with {conflicts.Count} scheduled appointments. Reassign or cancel them first.")
    {
        ConflictingAppointments = conflicts
            .Select(c => new ConflictingAppointment(
                c.Appointment.AppointmentId, c.Appointment.WorkOrderId, c.Appointment.WorkOrderReferenceNumber,
                c.Appointment.StartUtc, c.Appointment.EndUtc, c.Reason))
            .ToList();
    }

    public IReadOnlyList<ConflictingAppointment> ConflictingAppointments { get; }

    /// <summary>Throws if there are any conflicts.</summary>
    public static void ThrowIfAny(IReadOnlyList<ProfileConflict> conflicts)
    {
        if (conflicts.Count > 0)
        {
            throw new AppointmentConflictException(conflicts);
        }
    }
}
