using FinancialApp.DAL.Repositories;

namespace FinancialApp.BLL.Services;

/// <summary>The incomes and expenses of one month, each converted to the primary currency.</summary>
public record MonthFigures(DateOnly Month, string Currency, IReadOnlyList<ConvertedOperation> Expenses, IReadOnlyList<ConvertedOperation> Incomes)
{
    public decimal TotalExpenses => Expenses.Sum(o => o.Amount);
    public decimal TotalIncome => Incomes.Sum(o => o.Amount);

    public decimal SpentIn(int categoryId) => Expenses.Where(o => o.Operation.CategoryId == categoryId).Sum(o => o.Amount);
    public decimal ReceivedIn(int categoryId) => Incomes.Where(o => o.Operation.CategoryId == categoryId).Sum(o => o.Amount);
}

/// <param name="Amount">The amount in the primary currency.</param>
public record ConvertedOperation(MonthOperation Operation, decimal Amount);
