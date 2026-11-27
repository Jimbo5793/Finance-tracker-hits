using FinancialApp.BLL.Models;

namespace FinancialApp.BLL.Services;

public interface IExchangeRateService
{
    Task<ConversionPreviewResult> PreviewAsync(string? from, string? to, string? amount, CancellationToken ct = default);
}