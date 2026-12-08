using System.Globalization;
using System.Text.Json;
using TradeJobbook.Application.Technicians;
using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Technicians;
using TradeJobbook.Domain.WorkOrders;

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

    /// <summary>Which fields of a labour entry changed, with its times before and after. The note's text is never copied.</summary>
    public static string LabourEntryChanged(Guid labourEntryId, LabourEntryChange change) => Serialize(new
    {
        labourEntryId,
        fields = change.ChangedFields,
        before = new { startUtc = change.OldStartUtc, endUtc = change.OldEndUtc },
        after = new { startUtc = change.NewStartUtc, endUtc = change.NewEndUtc }
    });

    /// <summary>A deleted labour entry's times. The note's text is never copied.</summary>
    public static string LabourEntryDeleted(LabourEntry entry) =>
        Serialize(new { labourEntryId = entry.Id, startUtc = entry.StartUtc, endUtc = entry.EndUtc });

    /// <summary>Which fields of a material usage changed, with its quantity before and after. Descriptions and units aren't copied.</summary>
    public static string MaterialUsageChanged(Guid materialUsageId, MaterialUsageChange change) => Serialize(new
    {
        materialUsageId,
        fields = change.ChangedFields,
        before = new { quantity = change.OldQuantity },
        after = new { quantity = change.NewQuantity }
    });

    /// <summary>A deleted material usage's quantity. Descriptions and units aren't copied.</summary>
    public static string MaterialUsageDeleted(MaterialUsage usage) =>
        Serialize(new { materialUsageId = usage.Id, quantity = usage.Quantity });

    /// <summary>Which fields of a job photo changed (the caption). The caption's text is never copied.</summary>
    public static string JobAttachmentChanged(Guid attachmentId, IEnumerable<string> fieldNames) =>
        Serialize(new { attachmentId, fields = fieldNames.ToList() });

    /// <summary>A deleted job photo's type and size. Its file name and caption are never copied.</summary>
    public static string JobAttachmentDeleted(JobAttachment attachment) => Serialize(new
    {
        attachmentId = attachment.Id,
        contentType = attachment.ContentType,
        fileSizeBytes = attachment.FileSizeBytes
    });

    /// <summary>A technician cost rate that was added or removed: the hourly rate and the date it applies from.</summary>
    public static string CostRate(TechnicianCostRate rate) => Serialize(new
    {
        costRateId = rate.Id,
        hourlyRate = rate.HourlyRate,
        effectiveFrom = rate.EffectiveFrom
    });

    /// <summary>The customer charge before (null if none was set) and after.</summary>
    public static string CustomerChargeSet(AmountChange change) =>
        Serialize(new { before = change.OldAmount, after = change.NewAmount });

    /// <summary>A material line's unit cost before (null if none was set) and after. Descriptions aren't copied.</summary>
    public static string MaterialUnitCostSet(Guid materialUsageId, AmountChange change) =>
        Serialize(new { materialUsageId, before = change.OldAmount, after = change.NewAmount });

    /// <summary>An added or deleted travel or other cost: its type and amount. The description is never copied.</summary>
    public static string JobCostLine(JobCost cost) =>
        Serialize(new { jobCostId = cost.Id, type = cost.Type.ToString(), amount = cost.Amount });

    /// <summary>Which fields of a cost changed, with its type and amount before and after. The description is never copied.</summary>
    public static string JobCostChanged(Guid jobCostId, JobCostChange change) => Serialize(new
    {
        jobCostId,
        fields = change.ChangedFields,
        before = new { type = change.OldType.ToString(), amount = change.OldAmount },
        after = new { type = change.NewType.ToString(), amount = change.NewAmount }
    });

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
