namespace FinancialApp.BLL.Services;

/// <summary>
/// The rule: a month is closed from the first day of the next month, in the app's one time zone
/// (<see cref="Models.AppTimeOptions.TimeZone"/>). So on the 1st, the month of yesterday is closed.
/// Every check of "current month" and "closed month" uses this rule.
/// </summary>
public interface IMonthRule
{
    /// <summary>Today in the app's time zone.</summary>
    DateOnly Today { get; }

    /// <summary>The first day of the current month.</summary>
    DateOnly CurrentMonth { get; }

    /// <summary>True when the month of <paramref name="date"/> (any day of it) is before the current month.</summary>
    bool IsClosed(DateOnly date);

    /// <summary>True when <paramref name="date"/> is in the current month.</summary>
    bool IsCurrent(DateOnly date);
}
