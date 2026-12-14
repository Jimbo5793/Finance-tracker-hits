using FinancialApp.BLL.Models;

namespace FinancialApp.BLL.Services;

public interface IStatisticsService
{
    /// <summary>
    /// The incomes and expenses of the month (first day) in the primary currency, each with the rate of its own date.
    /// Refused when the user has no primary currency, or when an operation's currency has no rate.
    /// </summary>
    Task<ServiceResult<MonthFigures>> GetMonthFiguresAsync(int userId, DateOnly month, CancellationToken ct = default);

    /// <summary>Income, expenses and the result of a month, in the primary currency. A month without operations: all 0.</summary>
    Task<ServiceResult<MonthSummaryDto>> GetSummaryAsync(int userId, DateOnly month, CancellationToken ct = default);

    /// <summary>The spending of a month by category and subcategory, in the primary currency.</summary>
    Task<ServiceResult<MonthSpendingDto>> GetSpendingAsync(int userId, DateOnly month, CancellationToken ct = default);

    Task<ServiceResult<MonthIncomeDto>> GetIncomeAsync(int userId, DateOnly month, CancellationToken ct = default);
    Task<ServiceResult<YearOverviewDto>> GetYearAsync(int userId, int year, CancellationToken ct = default);
}
