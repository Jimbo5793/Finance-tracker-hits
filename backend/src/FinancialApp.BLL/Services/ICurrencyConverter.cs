using FinancialApp.BLL.Models;

namespace FinancialApp.BLL.Services;

public interface ICurrencyConverter
{
    Task<ConversionResult> ConvertAsync(
        decimal amount, string from, string to, DateOnly date, CancellationToken ct = default);
}