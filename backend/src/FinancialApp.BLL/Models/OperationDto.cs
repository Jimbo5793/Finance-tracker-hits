namespace FinancialApp.BLL.Models;

public record OperationDto(
    int Id,
    int WalletId,
    string Type,
    string Title,
    decimal Amount,
    DateOnly Date,
    int? CategoryId,
    int? SubcategoryId,
    bool? Mandatory,
    string? Comment,
    decimal? TaxAmount);