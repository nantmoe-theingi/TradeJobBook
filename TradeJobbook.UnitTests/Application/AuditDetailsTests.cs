using System.Text.Json;
using TradeJobbook.Application.Audit;
using TradeJobbook.Domain.Technicians;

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
}
