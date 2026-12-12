using FinancialApp.BLL.Models;

namespace FinancialApp.BLL.Services;

public interface IExchangeRateService
{
    Task<ConversionPreviewResult> PreviewAsync(string? from, string? to, string? amount, CancellationToken ct = default);

    /// <summary>
    /// The daily rates of from → to between start and end (yyyy-MM-dd; default: the 30 days up to today), newest first.
    /// Pairs without a direct rate are calculated the same way as the conversion preview. from equal to to is an error on "to".
    /// Days without a rate are left out, and no rates at all is an empty list. Start after end is an error on "start";
    /// a range of more than 366 days is an error on "end" (it is not cut).
    /// </summary>
    Task<ServiceResult<RateHistoryDto>> GetHistoryAsync(
        string? from, string? to, string? start, string? end, CancellationToken ct = default);
}