using FinancialApp.BLL.Models;
using FinancialApp.BLL.Services;
using Microsoft.Extensions.Options;

namespace FinancialApp.API.Jobs;

public class RecurringJobService(
    IServiceScopeFactory scopes,
    IOptions<RecurringJobOptions> options,
    TimeProvider time,
    ILogger<RecurringJobService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var o = options.Value;
        if (!o.Enabled)
        {
            logger.LogInformation("Recurring operations job is disabled (RecurringJob:Enabled=false).");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IRecurringJob>().RunAsync(time.GetUtcNow(), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Recurring operations job crashed.");
            }

            try
            {
                await Task.Delay(o.PollInterval, time, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}