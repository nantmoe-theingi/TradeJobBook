using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.Scheduling;

/// <summary>
/// Time limits shared by work order estimates and appointments (see CLAUDE.md, Scenario 2).
/// </summary>
public static class SchedulingRules
{
    public const int SlotMinutes = 15;
    public const int MinDurationMinutes = 15;
    public const int MaxDurationMinutes = 600;
    public const int DefaultEstimatedDurationMinutes = 60;

    internal static int EnsureValidDuration(int minutes, string fieldName)
    {
        if (minutes < MinDurationMinutes || minutes > MaxDurationMinutes || minutes % SlotMinutes != 0)
        {
            throw new DomainException(
                $"{fieldName} must be between {MinDurationMinutes} and {MaxDurationMinutes} minutes, in {SlotMinutes}-minute steps.");
        }

        return minutes;
    }
}
