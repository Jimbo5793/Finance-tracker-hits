namespace FinancialApp.DAL.Repositories;

/// <summary>An income or expense with what the statistics need: its wallet's currency and the category names.</summary>
public record MonthOperation(
    int Id,
    string Type,
    decimal Amount,
    string Currency,
    DateOnly Date,
    int? CategoryId,
    string? CategoryName,
    string? CategoryIcon,
    int? SubcategoryId,
    string? SubcategoryName);
