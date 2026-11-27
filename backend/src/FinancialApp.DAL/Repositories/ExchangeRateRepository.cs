using FinancialApp.DB;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.DAL.Repositories;

public class ExchangeRateRepository(AppDbContext db) : IExchangeRateRepository
{
    public async Task<RateLookup> GetRatesAsync(
        IReadOnlyCollection<string> currencies, DateOnly date, CancellationToken ct = default)
    {
        var wanted = currencies.Select(c => c.Trim().ToUpperInvariant()).Distinct().ToArray();
        if (wanted.Length == 0)
            return new RateLookup(null, new Dictionary<string, decimal>(), []);

        var commonDate = await db.ExchangeRates.AsNoTracking()
            .Where(r => wanted.Contains(r.CurrencyCode) && r.RateDate <= date)
            .GroupBy(r => r.RateDate)
            .Where(g => g.Count() == wanted.Length)
            .OrderByDescending(g => g.Key)
            .Select(g => (DateOnly?)g.Key)
            .FirstOrDefaultAsync(ct);

        if (commonDate is null)
        {
            var withRates = await db.ExchangeRates.AsNoTracking()
                .Where(r => wanted.Contains(r.CurrencyCode) && r.RateDate <= date)
                .Select(r => r.CurrencyCode)
                .Distinct()
                .ToListAsync(ct);

            var missing = wanted.Except(withRates).ToList();
            return missing.Count > 0
                ? new RateLookup(null, new Dictionary<string, decimal>(), missing)
                : new RateLookup(null, new Dictionary<string, decimal>(), wanted.ToList(), NoCommonDate: true);
        }

        var day = commonDate.Value;
        var rates = await db.ExchangeRates.AsNoTracking()
            .Where(r => wanted.Contains(r.CurrencyCode) && r.RateDate == day)
            .ToDictionaryAsync(r => r.CurrencyCode, r => r.Rate, ct);

        return new RateLookup(day, rates, []);
    }
}