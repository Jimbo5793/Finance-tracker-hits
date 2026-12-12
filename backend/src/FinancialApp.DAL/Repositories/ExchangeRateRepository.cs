using FinancialApp.DB;
using FinancialApp.DB.Entities;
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

    public async Task<IReadOnlyList<ExchangeRate>> GetHistoryAsync(
        IReadOnlyCollection<string> currencies, DateOnly? start, DateOnly end, CancellationToken ct = default)
    {
        var wanted = currencies.Select(c => c.Trim().ToUpperInvariant()).Distinct().ToArray();
        return await db.ExchangeRates.AsNoTracking()
            .Where(r => wanted.Contains(r.CurrencyCode) && r.RateDate <= end && (start == null || r.RateDate >= start))
            .ToListAsync(ct);
    }

    public async Task SaveRatesAsync(
        DateOnly date, IReadOnlyDictionary<string, decimal> rates, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var codes = rates.Keys.ToArray();
        var existing = await db.ExchangeRates
            .Where(r => r.RateDate == date && codes.Contains(r.CurrencyCode))
            .ToDictionaryAsync(r => r.CurrencyCode, ct);

        foreach (var (code, rate) in rates)
        {
            if (existing.TryGetValue(code, out var row))
            {
                row.Rate = rate;
                row.FetchedAt = DateTime.UtcNow;
            }
            else
                db.ExchangeRates.Add(new ExchangeRate { CurrencyCode = code, RateDate = date, Rate = rate });
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
