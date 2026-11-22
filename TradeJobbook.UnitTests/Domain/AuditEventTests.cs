using TradeJobbook.Domain.Audit;
using TradeJobbook.Domain.Common;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Domain;

public class AuditEventTests
{
    private static readonly Guid TechnicianId = Guid.Parse("d0000000-0000-0000-0000-000000000001");

    [Fact]
    public void Create_RecordsTargetActionActorAndTime()
    {
        var auditEvent = AuditEvent.Create(
            AuditTargetType.Technician, TechnicianId, AuditAction.TechnicianTimeOffAdded, TestData.AdminUserId,
            """{"startUtc":"2026-12-01T20:00:00Z","endUtc":"2026-12-02T04:00:00Z"}""", TestData.UtcNow);

        Assert.NotEqual(Guid.Empty, auditEvent.Id);
        Assert.Equal(AuditTargetType.Technician, auditEvent.TargetType);
        Assert.Equal(TechnicianId, auditEvent.TargetId);
        Assert.Equal(AuditAction.TechnicianTimeOffAdded, auditEvent.Action);
        Assert.Equal(TestData.AdminUserId, auditEvent.ActorUserId);
        Assert.Equal(TestData.UtcNow, auditEvent.OccurredAtUtc);
        Assert.NotNull(auditEvent.Details);
    }

    [Fact]
    public void Create_WithoutDetails_StoresNull()
    {
        var auditEvent = AuditEvent.Create(
            AuditTargetType.User, TestData.AdminUserId, AuditAction.PasswordChanged, TestData.AdminUserId, "  ", TestData.UtcNow);

        Assert.Null(auditEvent.Details);
    }

    [Fact]
    public void Create_NoActorOrTarget_Throws()
    {
        Assert.Throws<DomainException>(() => AuditEvent.Create(
            AuditTargetType.Technician, TechnicianId, AuditAction.TechnicianDeactivated, Guid.Empty, null, TestData.UtcNow));

        Assert.Throws<DomainException>(() => AuditEvent.Create(
            AuditTargetType.Technician, Guid.Empty, AuditAction.TechnicianDeactivated, TestData.AdminUserId, null, TestData.UtcNow));
    }

    [Fact]
    public void Create_UndefinedActionOrTargetType_Throws()
    {
        Assert.Throws<DomainException>(() => AuditEvent.Create(
            AuditTargetType.Technician, TechnicianId, (AuditAction)99, TestData.AdminUserId, null, TestData.UtcNow));

        Assert.Throws<DomainException>(() => AuditEvent.Create(
            (AuditTargetType)0, TechnicianId, AuditAction.TechnicianDeactivated, TestData.AdminUserId, null, TestData.UtcNow));
    }

    [Fact]
    public void Create_DetailsTooLong_Throws()
    {
        Assert.Throws<DomainException>(() => AuditEvent.Create(
            AuditTargetType.WorkOrder, TechnicianId, AuditAction.WorkOrderEdited, TestData.AdminUserId,
            new string('a', AuditEvent.DetailsMaxLength + 1), TestData.UtcNow));
    }
}
