namespace FinancialApp.DAL.Repositories;

public interface IExchangeRateRepository
{
    Task<RateLookup> GetRatesAsync(IReadOnlyCollection<string> currencies, DateOnly date, CancellationToken ct = default);

    /// <summary>
    /// Saves the rates for one day in a single transaction: a currency that already has a rate
    /// for that day gets the new value, the others get a new row.
    /// </summary>
    Task SaveRatesAsync(DateOnly date, IReadOnlyDictionary<string, decimal> rates, CancellationToken ct = default);
}

public record RateLookup(
    DateOnly? Date,
    IReadOnlyDictionary<string, decimal> Rates,
    IReadOnlyList<string> MissingCurrencies,
    bool NoCommonDate = false)
{
    public bool Found => Date is not null;
}