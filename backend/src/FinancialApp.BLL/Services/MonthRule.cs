using FinancialApp.BLL.Models;
using Microsoft.Extensions.Options;

namespace FinancialApp.BLL.Services;

public class MonthRule(TimeProvider time, IOptions<AppTimeOptions> options) : IMonthRule
{
    public const string ClosedMonthMessage = "This month is closed. Months before the current month cannot be changed.";

    private readonly TimeZoneInfo _zone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), _zone).DateTime);

    public DateOnly CurrentMonth => Months.FirstDay(Today);

    public bool IsClosed(DateOnly date) => Months.FirstDay(date) < CurrentMonth;

    public bool IsCurrent(DateOnly date) => Months.FirstDay(date) == CurrentMonth;
}
