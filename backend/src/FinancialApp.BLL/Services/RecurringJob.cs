using FinancialApp.BLL.Models;
using FinancialApp.DAL.Repositories;
using FinancialApp.DB.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FinancialApp.BLL.Services;

public class RecurringJob(
    IRecurringOperationRepository schedules,
    IRecurringRunIssueRepository issues,
    IOptions<AppTimeOptions> appTime,
    IOptions<RecurringJobOptions> options,
    ILogger<RecurringJob> logger) : IRecurringJob
{
    public const string ClosedMonthReason = "The run is in a closed month.";

    private readonly TimeZoneInfo _zone = TimeZoneInfo.FindSystemTimeZoneById(appTime.Value.TimeZone);

    public async Task<RecurringJobResult> RunAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        var local = TimeZoneInfo.ConvertTime(now, _zone).DateTime;
        var today = DateOnly.FromDateTime(local);
        var dueThrough = TimeOnly.FromDateTime(local) >= options.Value.RunAt ? today : today.AddDays(-1);
        var currentMonth = Months.FirstDay(today);

        int recorded = 0, missed = 0, failed = 0;
        foreach (var id in await schedules.GetDueIdsAsync(dueThrough, ct))
        {
            try
            {
                var (scheduleRecorded, scheduleMissed, scheduleFailed) =
                    await RunScheduleAsync(id, dueThrough, currentMonth, ct);
                recorded += scheduleRecorded;
                missed += scheduleMissed;
                failed += scheduleFailed;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                failed++;
                logger.LogError(ex, "Recurring operation {ScheduleId}: the job could not handle this schedule. It will be tried again.", id);
            }
        }

        if (recorded + missed + failed > 0)
            logger.LogInformation("Recurring operations job: {Recorded} recorded, {Missed} in a closed month, {Failed} failed.",
                recorded, missed, failed);

        return new RecurringJobResult(recorded, missed, failed);
    }

    private async Task<(int Recorded, int Missed, int Failed)> RunScheduleAsync(
        int id, DateOnly dueThrough, DateOnly currentMonth, CancellationToken ct)
    {
        var schedule = await schedules.GetAsync(id, ct);
        if (schedule is null || !schedule.IsActive)
            return (0, 0, 0);

        var from = schedule.StartsOn;
        if (schedule.LastRunOn is { } last && last.AddDays(1) > from)
            from = last.AddDays(1);

        var maxAttempts = Math.Max(1, options.Value.MaxAttempts);
        int recorded = 0, missed = 0, failed = 0;
        var runsDone = schedule.RunsDone;
        while (true)
        {
            var date = RecurringSchedule.OnOrAfter(from, schedule.DayOfMonth);
            if (date > dueThrough)
                break;
            if (schedule.EndsOn is { } endsOn && date > endsOn)
                break;
            if (schedule.MaxRuns is { } maxRuns && runsDone >= maxRuns)
                break;

            if (Months.FirstDay(date) < currentMonth)
            {
                logger.LogWarning(
                    "Recurring operation {ScheduleId}: the run of {RunDate:yyyy-MM-dd} is in a closed month and was not recorded. Check it manually.",
                    id, date);
                await issues.SaveAsync(id, date, RunIssueStatuses.NeedsCheck, 0, ClosedMonthReason, ct);
                await schedules.MarkMissedAsync(id, date, ct);
                missed++;
                from = date.AddDays(1);
                continue;
            }

            var issue = await issues.GetAsync(id, date, ct);
            RecordRunResult result;
            try
            {
                result = await schedules.RecordRunAsync(id, date, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                failed++;
                var attempts = (issue?.Attempts ?? 0) + 1;
                var reason = Describe(ex);

                if (attempts < maxAttempts)
                {
                    await issues.SaveAsync(id, date, RunIssueStatuses.Retrying, attempts, reason, ct);
                    logger.LogWarning(ex,
                        "Recurring operation {ScheduleId}: recording the run of {RunDate:yyyy-MM-dd} failed (try {Attempt} of {MaxAttempts}). It will be tried again.",
                        id, date, attempts, maxAttempts);
                    break;
                }

                await issues.SaveAsync(id, date, RunIssueStatuses.NeedsCheck, attempts, reason, ct);
                await schedules.MarkMissedAsync(id, date, ct);
                logger.LogError(ex,
                    "Recurring operation {ScheduleId}: the run of {RunDate:yyyy-MM-dd} failed {MaxAttempts} times. It is left for a manual check.",
                    id, date, maxAttempts);
                from = date.AddDays(1);
                continue;
            }

            if (result.Outcome == RecordRunOutcome.Stopped)
                break;

            if (result.Outcome == RecordRunOutcome.Recorded)
            {
                recorded++;
                runsDone++;
                logger.LogInformation("Recurring operation {ScheduleId}: the run of {RunDate:yyyy-MM-dd} is recorded as operation {OperationId}.",
                    id, date, result.OperationId);
                if (issue is not null)
                    await issues.ResolveAsync(id, date, ct);
            }

            from = date.AddDays(1);
        }

        return (recorded, missed, failed);
    }

    private static string Describe(Exception ex)
    {
        var text = ex.InnerException is null
            ? ex.GetType().Name
            : $"{ex.GetType().Name} / {ex.InnerException.GetType().Name}";
        return text.Length <= RecurringRunIssue.MaxErrorLength ? text : text[..RecurringRunIssue.MaxErrorLength];
    }
}