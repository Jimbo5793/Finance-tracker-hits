namespace FinancialApp.DAL.Repositories;

public interface IExchangeRateRepository
{
    Task<RateLookup> GetRatesAsync(IReadOnlyCollection<string> currencies, DateOnly date, CancellationToken ct = default);
}

public record RateLookup(
    DateOnly? Date,
    IReadOnlyDictionary<string, decimal> Rates,
    IReadOnlyList<string> MissingCurrencies,
    bool NoCommonDate = false)
{
    public bool Found => Date is not null;
}