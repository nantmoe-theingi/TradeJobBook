namespace TradeJobbook.Application.Technicians;

public static class Weekdays
{
    /// <summary>Sort key that puts Monday first and Sunday last, as New Zealand weeks are shown.</summary>
    public static int MondayFirst(DayOfWeek day) => ((int)day + 6) % 7;
}
