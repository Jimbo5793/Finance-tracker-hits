using FinancialApp.BLL.Models;
using FinancialApp.DAL.Repositories;
using FinancialApp.DB.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FinancialApp.BLL.Services;

public class RateJob(
    IRateProvider provider,
    ICurrencyRepository currencies,
    IExchangeRateRepository rates,
    IRateJobRunRepository runs,
    IOptions<RateJobOptions> options,
    TimeProvider time,
    ILogger<RateJob> logger) : IRateJob
{
    public async Task<RateJobRun> RunAsync(CancellationToken ct = default)
    {
        var o = options.Value;
        var maxAttempts = Math.Max(1, o.MaxAttempts);
        var run = new RateJobRun { StartedAt = Now() };
        logger.LogInformation("Exchange rate job started.");

        var codes = (await currencies.GetAllAsync(ct)).Select(c => c.Code).ToList();

        RateBatch? batch = null;
        string? error = null;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            run.Attempts = attempt;
            (batch, error) = await TryGetBatchAsync(codes, ct);
            if (batch is not null)
                break;

            if (attempt < maxAttempts)
            {
                logger.LogWarning("Exchange rate job: attempt {Attempt} of {MaxAttempts} failed: {Error} Trying again in {Delay}.",
                    attempt, maxAttempts, error, o.RetryDelay);
                await Task.Delay(o.RetryDelay, time, ct);
            }
        }

        if (batch is not null)
        {
            try
            {
                await rates.SaveRatesAsync(batch.RateDate, batch.Rates, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                (batch, error) = (null, "The rates could not be saved: " + ex.Message);
            }
        }

        if (batch is null)
        {
            run.Status = RateJobStatuses.Failed;
            run.Error = Shorten(error!);
            logger.LogError("Exchange rate job failed after {Attempts} attempt(s): {Error} The saved rates were not changed.",
                run.Attempts, error);
        }
        else
        {
            run.Status = RateJobStatuses.Succeeded;
            run.RateDate = batch.RateDate;
            logger.LogInformation("Exchange rate job saved {Count} rates for {Date} after {Attempts} attempt(s).",
                batch.Rates.Count, batch.RateDate, run.Attempts);
        }

        run.FinishedAt = Now();
        await runs.AddAsync(run, ct);
        return run;
    }

    public async Task<RateJobRun?> RunIfNoRatesAsync(CancellationToken ct = default)
    {
        var codes = (await currencies.GetAllAsync(ct)).Select(c => c.Code).ToList();
        if (codes.Count == 0) return null;

        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var lookup = await rates.GetRatesAsync(codes, today, ct);
        if (lookup.Found) return null;

        logger.LogInformation("No usable exchange rates saved. Running the exchange rate job once now.");
        return await RunAsync(ct);
    }

    /// <summary>The batch with only the wanted currencies, or why it cannot be used.</summary>
    private async Task<(RateBatch? Batch, string? Error)> TryGetBatchAsync(IReadOnlyList<string> codes, CancellationToken ct)
    {
        RateBatch batch;
        try
        {
            batch = await provider.GetLatestRatesAsync(codes, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return (null, ex.Message);
        }

        // The adapter already refuses incomplete answers; this also protects against any other IRateProvider.
        var problems = new List<string>();
        if (batch.RateDate == default)
            problems.Add("The batch has no date.");
        foreach (var code in codes)
        {
            if (!batch.Rates.TryGetValue(code, out var rate))
                problems.Add($"There is no rate for {code}.");
            else if (rate <= 0)
                problems.Add($"The rate for {code} must be above 0: {rate}.");
        }

        if (problems.Count > 0)
            return (null, "Incomplete batch: " + string.Join(" ", problems));

        var wanted = codes.ToDictionary(c => c, c => batch.Rates[c]);
        return (batch with { Rates = wanted }, null);
    }

    private DateTime Now() => time.GetUtcNow().UtcDateTime;

    private static string Shorten(string text) =>
        text.Length <= RateJobRun.MaxErrorLength ? text : text[..(RateJobRun.MaxErrorLength - 3)] + "...";
}
