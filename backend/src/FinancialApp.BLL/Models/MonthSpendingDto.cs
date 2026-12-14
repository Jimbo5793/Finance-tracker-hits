namespace FinancialApp.BLL.Models;

/// <summary>
/// The expenses of one month in the primary currency, by category (largest first) and subcategory.
/// Incomes and transfers are not counted. Expenses without a category are under a category with id null.
/// </summary>
public record MonthSpendingDto(string Month, string Currency, decimal Total, IReadOnlyList<CategorySpendingDto> Categories, int Transactions = 0);

/// <summary><see cref="Total"/> also holds the expenses of the category that have no subcategory.</summary>
public record CategorySpendingDto(int? CategoryId, string Name, string? Icon, decimal Total, IReadOnlyList<SubcategorySpendingDto> Subcategories, int Transactions = 0);

public record SubcategorySpendingDto(int SubcategoryId, string Name, decimal Total, int Transactions = 0);
