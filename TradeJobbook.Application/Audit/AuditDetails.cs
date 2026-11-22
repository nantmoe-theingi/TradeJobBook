using System.Globalization;
using System.Text.Json;
using TradeJobbook.Application.Technicians;
using TradeJobbook.Domain.Technicians;

namespace TradeJobbook.Application.Audit;

/// <summary>
/// Builds the short JSON summaries stored in <see cref="Domain.Audit.AuditEvent.Details"/>. Only these builders are
/// used, so the details never contain passwords or the free-text time-off reason.
/// </summary>
public static class AuditDetails
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>The names of the fields that changed, without their values.</summary>
    public static string ChangedFields(IEnumerable<string> fieldNames) =>
        Serialize(new { fields = fieldNames.ToList() });

    public static string SkillsChanged(SkillChanges changes) =>
        Serialize(new { added = changes.AddedCategoryIds, removed = changes.RemovedCategoryIds });

    public static string WorkingHoursChanged(IEnumerable<WorkingHoursBlock> before, IEnumerable<WorkingHoursBlock> after) =>
        Serialize(new { before = Describe(before), after = Describe(after) });

    /// <summary>The time range only. The reason is private and deliberately left out.</summary>
    public static string TimeOff(DateTime startUtc, DateTime endUtc) =>
        Serialize(new { startUtc, endUtc });

    private static IEnumerable<object> Describe(IEnumerable<WorkingHoursBlock> blocks) =>
        blocks
            .OrderBy(b => Weekdays.MondayFirst(b.DayOfWeek))
            .Select(b => new
            {
                day = b.DayOfWeek.ToString(),
                start = b.StartTime.ToString("HH:mm", CultureInfo.InvariantCulture),
                end = b.EndTime.ToString("HH:mm", CultureInfo.InvariantCulture)
            })
            .ToList();

    private static string Serialize(object value) => JsonSerializer.Serialize(value, JsonOptions);
}
