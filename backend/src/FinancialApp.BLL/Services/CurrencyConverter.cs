using FinancialApp.BLL.Models;
using FinancialApp.DAL.Repositories;

namespace FinancialApp.BLL.Services;

public class CurrencyConverter(IExchangeRateRepository rates) : ICurrencyConverter
{
    public async Task<ConversionResult> ConvertAsync(
        decimal amount, string from, string to, DateOnly date, CancellationToken ct = default)
    {
        from = from.Trim().ToUpperInvariant();
        to = to.Trim().ToUpperInvariant();

        if (from == to)
            return ConversionResult.Ok(new Conversion(amount, 1m, null));

        var lookup = await rates.GetRatesAsync([from, to], date, ct);
        if (!lookup.Found)
            return ConversionResult.NoRate(lookup.MissingCurrencies, lookup.NoCommonDate);

        var fromRate = lookup.Rates[from];
        var toRate = lookup.Rates[to];

        var converted = decimal.Round(amount * toRate / fromRate, 2, MidpointRounding.AwayFromZero);
        var rate = decimal.Round(toRate / fromRate, 8, MidpointRounding.AwayFromZero);

        return ConversionResult.Ok(new Conversion(converted, rate, lookup.Date));
    }
}