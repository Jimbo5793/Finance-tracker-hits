namespace FinancialApp.BLL.Models;

/// <summary>
/// One answer from the rate provider: how many units of each currency one unit of
/// <see cref="BaseCurrency"/> buys on <see cref="RateDate"/> (so the base currency itself is 1).
/// </summary>
public record RateBatch(string BaseCurrency, DateOnly RateDate, IReadOnlyDictionary<string, decimal> Rates);
