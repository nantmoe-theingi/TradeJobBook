using System.Text.Json;
using TradeJobbook.Application.Audit;
using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.Technicians;
using TradeJobbook.Domain.WorkOrders;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Application;

public class AuditDetailsTests
{
    [Fact]
    public void TimeOff_RecordsOnlyTheTimeRange()
    {
        var start = new DateTime(2026, 12, 1, 19, 0, 0, DateTimeKind.Utc);

        var json = JsonDocument.Parse(AuditDetails.TimeOff(start, start.AddHours(8))).RootElement;

        Assert.Equal(new[] { "startUtc", "endUtc" }, json.EnumerateObject().Select(p => p.Name));
        Assert.Equal(start, json.GetProperty("startUtc").GetDateTime().ToUniversalTime());
    }

    [Fact]
    public void WorkingHoursChanged_RecordsBeforeAndAfter_MondayFirst()
    {
        var before = new[] { new WorkingHoursBlock(DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(17, 0)) };
        var after = new[]
        {
            new WorkingHoursBlock(DayOfWeek.Sunday, new TimeOnly(9, 0), new TimeOnly(12, 0)),
            new WorkingHoursBlock(DayOfWeek.Monday, new TimeOnly(7, 30), new TimeOnly(15, 30))
        };

        var json = AuditDetails.WorkingHoursChanged(before, after);

        Assert.Equal(
            """{"before":[{"day":"Monday","start":"08:00","end":"17:00"}],"after":[{"day":"Monday","start":"07:30","end":"15:30"},{"day":"Sunday","start":"09:00","end":"12:00"}]}""",
            json);
    }

    [Fact]
    public void SkillsChanged_RecordsAddedAndRemovedCategoryIds()
    {
        var added = Guid.NewGuid();
        var removed = Guid.NewGuid();

        var json = AuditDetails.SkillsChanged(new SkillChanges([added], [removed]));

        Assert.Equal($$"""{"added":["{{added}}"],"removed":["{{removed}}"]}""", json);
    }

    [Fact]
    public void ChangedFields_RecordsFieldNamesOnly()
    {
        Assert.Equal("""{"fields":["DisplayName","Phone"]}""", AuditDetails.ChangedFields(["DisplayName", "Phone"]));
    }

    [Fact]
    public void LabourEntryChanged_RecordsTheFieldsAndTimesBeforeAndAfter_ButNotTheNote()
    {
        var id = Guid.NewGuid();
        var before = new DateTime(2026, 11, 22, 20, 0, 0, DateTimeKind.Utc);
        var change = new LabourEntryChange(["Start", "Note"], before, before.AddHours(1), before.AddMinutes(-10), before.AddHours(1));

        var json = JsonDocument.Parse(AuditDetails.LabourEntryChanged(id, change)).RootElement;

        Assert.Equal(new[] { "labourEntryId", "fields", "before", "after" }, json.EnumerateObject().Select(p => p.Name));
        Assert.Equal(id, json.GetProperty("labourEntryId").GetGuid());
        Assert.Equal(new[] { "Start", "Note" }, json.GetProperty("fields").EnumerateArray().Select(f => f.GetString()));
        Assert.Equal(new[] { "startUtc", "endUtc" }, json.GetProperty("before").EnumerateObject().Select(p => p.Name));
        Assert.Equal(before.AddMinutes(-10), json.GetProperty("after").GetProperty("startUtc").GetDateTime().ToUniversalTime());
    }

    [Fact]
    public void MaterialUsageChanged_RecordsTheQuantityBeforeAndAfter_ButNoDescriptionOrUnit()
    {
        var change = new MaterialUsageChange(["Description", "Quantity", "Unit"], 2m, "secret-unit", 2.5m, "other-unit");

        var json = AuditDetails.MaterialUsageChanged(Guid.NewGuid(), change);

        var root = JsonDocument.Parse(json).RootElement;
        Assert.Equal((2m, 2.5m), (root.GetProperty("before").GetProperty("quantity").GetDecimal(), root.GetProperty("after").GetProperty("quantity").GetDecimal()));
        Assert.Contains("Unit", root.GetProperty("fields").EnumerateArray().Select(f => f.GetString())); // the field name only
        Assert.DoesNotContain("secret", json);
        Assert.DoesNotContain("other-unit", json);
    }

    [Fact]
    public void JobAttachmentAuditDetails_NeverIncludeTheFileNameOrCaption()
    {
        var plumbing = TestData.NewTradeType();
        var category = TestData.NewCategory(plumbing);
        var start = TestData.UtcNow.AddDays(1);
        var workOrder = WorkOrder.ConvertFrom(
            TestData.NewReviewedRequest(plumbing, category), "WO-000001", plumbing, category,
            ServiceRequestPriority.Normal, "Title", "Description", 60,
            TestData.AdminUserId, TestData.UtcNow);
        var visit = Appointment.Schedule(
            workOrder.Id, Guid.NewGuid(), start, 60, TestData.AdminUserId, start.AddDays(-1));
        workOrder.MarkScheduled(TestData.AdminUserId, start.AddDays(-1));
        var userId = Guid.NewGuid();
        workOrder.Start(visit, userId, start);
        var photo = workOrder.AddAttachment(visit, userId, "secret-name.jpg", "path", "image/jpeg", 1234, "secret caption", start);

        var changed = AuditDetails.JobAttachmentChanged(photo.Id, ["Caption"]);
        var deleted = AuditDetails.JobAttachmentDeleted(photo);

        Assert.Equal($$"""{"attachmentId":"{{photo.Id}}","fields":["Caption"]}""", changed);
        Assert.Equal($$"""{"attachmentId":"{{photo.Id}}","contentType":"image/jpeg","fileSizeBytes":1234}""", deleted);
    }

    [Fact]
    public void CostRate_RecordsTheRateAndItsEffectiveDate()
    {
        var technician = Technician.Create(Guid.NewGuid(), null, TestData.UtcNow);
        var rate = technician.AddCostRate(45.50m, new DateOnly(2026, 12, 1), TestData.AdminUserId, TestData.UtcNow);

        Assert.Equal($$"""{"costRateId":"{{rate.Id}}","hourlyRate":45.50,"effectiveFrom":"2026-12-01"}""", AuditDetails.CostRate(rate));
    }

    [Fact]
    public void CustomerChargeSet_RecordsTheChargeBeforeAndAfter()
    {
        Assert.Equal("""{"before":null,"after":250.00}""", AuditDetails.CustomerChargeSet(new AmountChange(null, 250.00m)));
        Assert.Equal("""{"before":250.00,"after":0}""", AuditDetails.CustomerChargeSet(new AmountChange(250.00m, 0m)));
    }

    [Fact]
    public void MaterialUnitCostSet_RecordsTheLineAndItsUnitCostBeforeAndAfter()
    {
        var materialUsageId = Guid.NewGuid();

        Assert.Equal(
            $$"""{"materialUsageId":"{{materialUsageId}}","before":12.50,"after":13.75}""",
            AuditDetails.MaterialUnitCostSet(materialUsageId, new AmountChange(12.50m, 13.75m)));
    }

    [Fact]
    public void JobCostChanged_RecordsTheFieldsAndTheTypeAndAmountBeforeAndAfter_ButNeverTheDescription()
    {
        var jobCostId = Guid.NewGuid();
        var change = new JobCostChange(["Type", "Description", "Amount"], JobCostType.Travel, 35m, JobCostType.Other, 12.50m);

        Assert.Equal(
            $$$"""{"jobCostId":"{{{jobCostId}}}","fields":["Type","Description","Amount"],"before":{"type":"Travel","amount":35},"after":{"type":"Other","amount":12.50}}""",
            AuditDetails.JobCostChanged(jobCostId, change));
    }
}
