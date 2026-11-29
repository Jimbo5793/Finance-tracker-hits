using FinancialApp.BLL.Models;
using FinancialApp.BLL.Services;
using Microsoft.Extensions.Options;

namespace FinancialApp.API.Jobs;

/// <summary>
/// Runs <see cref="IRateJob"/> once a day at RateJob:RunAtUtc while the backend is running.
/// A night when the backend was down is not caught up; the converter then uses the newest saved day.
/// </summary>
public class NightlyRateJobService(
    IServiceScopeFactory scopes,
    IOptions<RateJobOptions> options,
    TimeProvider time,
    ILogger<NightlyRateJobService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var o = options.Value;
        if (!o.Enabled)
        {
            logger.LogInformation("Exchange rate job is disabled (RateJob:Enabled=false).");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = time.GetUtcNow();
            var next = NextRun(now, o.RunAtUtc);
            logger.LogInformation("Next exchange rate job run: {Next:yyyy-MM-dd HH:mm} UTC.", next);

            try
            {
                await Task.Delay(next - now, time, stoppingToken);

                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IRateJob>().RunAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // e.g. the database is down; try again the next night
                logger.LogError(ex, "Exchange rate job crashed.");
            }
        }
    }

    /// <summary>The first moment after <paramref name="now"/> that is <paramref name="runAt"/> UTC.</summary>
    public static DateTimeOffset NextRun(DateTimeOffset now, TimeOnly runAt)
    {
        var utc = now.ToUniversalTime();
        var today = new DateTimeOffset(DateOnly.FromDateTime(utc.UtcDateTime).ToDateTime(runAt), TimeSpan.Zero);
        return today > utc ? today : today.AddDays(1);
    }
}
