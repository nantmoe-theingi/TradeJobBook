using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.Audit;

/// <summary>
/// A record of who did what to which account, technician profile or work order, and when. Written in the same
/// transaction as the change it describes; never changed afterwards.
/// </summary>
/// <remarks>
/// <see cref="Details"/> is a short JSON summary prepared by the Application layer. It must never contain
/// passwords or the free-text time-off reason.
/// </remarks>
public sealed class AuditEvent
{
    public const int DetailsMaxLength = 4000;

    public Guid Id { get; private set; }
    public AuditTargetType TargetType { get; private set; }
    public Guid TargetId { get; private set; }
    public AuditAction Action { get; private set; }
    public Guid ActorUserId { get; private set; }
    public DateTime OccurredAtUtc { get; private set; }
    public string? Details { get; private set; }

    // Required by Entity Framework Core when loading from the database.
    private AuditEvent()
    {
    }

    public static AuditEvent Create(
        AuditTargetType targetType,
        Guid targetId,
        AuditAction action,
        Guid actorUserId,
        string? details,
        DateTime utcNow)
    {
        return new AuditEvent
        {
            Id = Guid.NewGuid(),
            TargetType = Guard.DefinedEnum(targetType, "Audit target type"),
            TargetId = Guard.NotEmpty(targetId, "Audit target"),
            Action = Guard.DefinedEnum(action, "Audit action"),
            ActorUserId = Guard.NotEmpty(actorUserId, "Actor"),
            Details = Guard.Optional(details, DetailsMaxLength, "Audit details"),
            OccurredAtUtc = Guard.Utc(utcNow, "Audit date")
        };
    }
}

public enum AuditTargetType
{
    User = 1,
    Technician = 2,
    WorkOrder = 3
}

public enum AuditAction
{
    TechnicianAccountCreated = 1,
    TemporaryPasswordIssued = 2,
    PasswordChanged = 3,
    TechnicianDetailsChanged = 4,
    TechnicianSkillsChanged = 5,
    TechnicianWorkingHoursChanged = 6,
    TechnicianTimeOffAdded = 7,
    TechnicianTimeOffRemoved = 8,
    TechnicianDeactivated = 9,
    TechnicianReactivated = 10,
    WorkOrderEdited = 11,
    LabourEntryChanged = 12,
    LabourEntryDeleted = 13,
    MaterialUsageChanged = 14,
    MaterialUsageDeleted = 15,
    JobAttachmentChanged = 16,
    JobAttachmentDeleted = 17,
    TechnicianCostRateAdded = 18,
    TechnicianCostRateRemoved = 19,
    CustomerChargeSet = 20,
    MaterialUnitCostSet = 21,
    JobCostAdded = 22,
    JobCostChanged = 23,
    JobCostDeleted = 24
}
