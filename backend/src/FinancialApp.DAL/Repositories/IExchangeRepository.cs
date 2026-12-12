using FinancialApp.DB.Entities;

namespace FinancialApp.DAL.Repositories;

public interface IExchangeRateRepository
{
    Task<RateLookup> GetRatesAsync(IReadOnlyCollection<string> currencies, DateOnly date, CancellationToken ct = default);

    /// <summary>
    /// Saves the rates for one day in a single transaction: a currency that already has a rate
    /// for that day gets the new value, the others get a new row.
    /// </summary>
    /// <summary>All saved rates of these currencies from <paramref name="start"/> (null: the first) to <paramref name="end"/>.</summary>
    Task<IReadOnlyList<ExchangeRate>> GetHistoryAsync(
        IReadOnlyCollection<string> currencies, DateOnly? start, DateOnly end, CancellationToken ct = default);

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