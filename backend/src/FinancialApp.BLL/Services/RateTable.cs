using FinancialApp.DAL.Repositories;

namespace FinancialApp.BLL.Services;

/// <summary>
/// Saved rates loaded once, so many amounts can be converted without a query each. Converts the same way as
/// <see cref="CurrencyConverter"/>: with the newest day on or before the date on which both currencies have a rate.
/// When no such day exists (an operation from before the first saved rates), the first later day with both rates is used.
/// </summary>
public class RateTable
{
    private readonly Dictionary<string, SortedDictionary<DateOnly, decimal>> _rates;

    private RateTable(Dictionary<string, SortedDictionary<DateOnly, decimal>> rates) => _rates = rates;

    public static async Task<RateTable> LoadAsync(
        IExchangeRateRepository repository, IEnumerable<string> currencies, DateOnly upTo, CancellationToken ct = default)
    {
        var codes = currencies.Distinct().ToList();
        var rows = codes.Count == 0 ? [] : await repository.GetHistoryAsync(codes, null, upTo, ct);

        var rates = rows
            .GroupBy(r => r.CurrencyCode)
            .ToDictionary(g => g.Key, g => new SortedDictionary<DateOnly, decimal>(g.ToDictionary(r => r.RateDate, r => r.Rate)));
        return new RateTable(rates);
    }

    /// <summary>The amount in <paramref name="to"/>, rounded to cents, or null when there is no rate for the pair.</summary>
    public decimal? Convert(decimal amount, string from, string to, DateOnly date)
    {
        if (from == to) return amount;
        if (amount == 0) return 0;

        var rate = FindRates(from, to, date);
        if (rate is null) return null;

        return decimal.Round(amount * rate.Value.To / rate.Value.From, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>True when an amount in <paramref name="from"/> can be converted to <paramref name="to"/> on this date.</summary>
    public bool CanConvert(string from, string to, DateOnly date) => from == to || FindRates(from, to, date) is not null;

    private (decimal From, decimal To)? FindRates(string from, string to, DateOnly date)
    {
        if (!_rates.TryGetValue(from, out var fromRates) || !_rates.TryGetValue(to, out var toRates))
            return null;

        foreach (var day in fromRates.Keys.Where(d => d <= date).Reverse())
            if (toRates.TryGetValue(day, out var toRate))
                return (fromRates[day], toRate);

        foreach (var day in fromRates.Keys.Where(d => d > date))
            if (toRates.TryGetValue(day, out var toRate))
                return (fromRates[day], toRate);

        return null;
    }
}
