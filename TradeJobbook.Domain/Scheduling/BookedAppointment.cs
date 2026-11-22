namespace TradeJobbook.Domain.Scheduling;

/// <summary>
/// A scheduled appointment with the details the scheduling rules need: who, when, and the work order's category.
/// </summary>
public sealed record BookedAppointment(
    Guid AppointmentId,
    Guid TechnicianId,
    Guid WorkOrderId,
    string WorkOrderReferenceNumber,
    Guid ServiceCategoryId,
    DateTime StartUtc,
    DateTime EndUtc)
{
    public TimeSlot Slot => new(StartUtc, EndUtc);
}
