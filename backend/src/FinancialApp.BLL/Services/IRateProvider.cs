using FinancialApp.BLL.Models;

namespace FinancialApp.BLL.Services;

public interface IRateProvider
{
    /// <summary>
    /// Today's rates for the given currencies. The whole batch is refused with a
    /// <see cref="RateProviderException"/> if any currency is missing or has a rate that is not a number above 0,
    /// or if the API is too slow, unreachable or answers with an error.
    /// </summary>
    Task<RateBatch> GetLatestRatesAsync(IReadOnlyCollection<string> currencies, CancellationToken ct = default);
}
