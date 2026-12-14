namespace FinancialApp.BLL.Models;

public record MonthIncomeDto(string Month, string Currency, decimal Total, int Transactions, IReadOnlyList<CategoryIncomeDto> Categories);
public record CategoryIncomeDto(int? CategoryId, string Name, string? Icon, decimal Total, int Transactions);