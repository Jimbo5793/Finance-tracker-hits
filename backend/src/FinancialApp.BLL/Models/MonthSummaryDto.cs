namespace FinancialApp.BLL.Models;

/// <summary>Income, expenses and the result (income minus expenses) of a month, in the primary currency. Transfers are in neither.</summary>
public record MonthSummaryDto(string Month, string Currency, decimal Income, decimal Expenses, decimal Result);
