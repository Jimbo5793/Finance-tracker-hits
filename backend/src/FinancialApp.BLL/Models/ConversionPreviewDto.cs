namespace FinancialApp.BLL.Models;

public record ConversionPreviewDto(
    string From, string To, decimal Amount, decimal ConvertedAmount, decimal Rate, DateOnly? RateDate);