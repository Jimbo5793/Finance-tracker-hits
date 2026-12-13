namespace FinancialApp.BLL.Services;

public static class RecurringSchedule
{
    public const int MinDay = 1;
    public const int MaxDay = 31;

    public static DateOnly DateInMonth(int year, int month, int day)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(day, MinDay);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(day, MaxDay);
        return new DateOnly(year, month, Math.Min(day, DateTime.DaysInMonth(year, month)));
    }

    public static DateOnly DateInMonth(DateOnly anyDayOfMonth, int day) =>
        DateInMonth(anyDayOfMonth.Year, anyDayOfMonth.Month, day);

    public static DateOnly OnOrAfter(DateOnly from, int day)
    {
        var inThisMonth = DateInMonth(from, day);
        if (inThisMonth >= from)
            return inThisMonth;

        var nextMonth = new DateOnly(from.Year, from.Month, 1).AddMonths(1);
        return DateInMonth(nextMonth, day);
    }
    
    public static DateOnly? NextRunOn(DateOnly startsOn, int day, DateOnly? endsOn, DateOnly? lastRunOn, DateOnly today)
    {
        var from = startsOn > today ? startsOn : today;
        if (lastRunOn is { } last && last.AddDays(1) > from)
            from = last.AddDays(1);

        var next = OnOrAfter(from, day);
        return endsOn is { } end && next > end ? null : next;
    }
}