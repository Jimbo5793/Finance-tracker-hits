namespace FinancialApp.BLL.Models;

public record YearOverviewDto(int Year, string Currency, IReadOnlyList<MonthSummaryDto> Months,
    decimal TotalIncome, decimal TotalExpenses, decimal Net,
    int PositiveMonths, int CountedMonths, BestMonthDto? BestMonth, decimal AverageMonthlySpending);
public record BestMonthDto(string Month, decimal Result);