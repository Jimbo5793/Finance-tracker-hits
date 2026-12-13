using FinancialApp.BLL.Models;
using FinancialApp.DAL.Repositories;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FinancialApp.BLL.Services;

public class RecurringJob(
    IRecurringOperationRepository schedules,
    IOptions<AppTimeOptions> appTime,
    IOptions<RecurringJobOptions> options,
    ILogger<RecurringJob> logger) : IRecurringJob
{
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
                var (schedulesRecorded, schedulesMissed) = await RunScheduleAsync(id, dueThrough, currentMonth, ct);
                recorded += schedulesRecorded;
                missed += schedulesMissed;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                failed++;
                logger.LogError(ex, "Recurring operation {ScheduleId}: recording a run failed. It will be tried again.", id);
            }
        }

        if (recorded + missed + failed > 0)
            logger.LogInformation("Recurring operations job: {Recorded} recorded, {Missed} need a manual check, {Failed} failed.",
                recorded, missed, failed);

        return new RecurringJobResult(recorded, missed, failed);
    }

    private async Task<(int Recorded, int Missed)> RunScheduleAsync(
        int id, DateOnly dueThrough, DateOnly currentMonth, CancellationToken ct)
    {
        var schedule = await schedules.GetAsync(id, ct);
        if (schedule is null || !schedule.IsActive)
            return (0, 0);

        var from = schedule.StartsOn;
        if (schedule.LastRunOn is { } last && last.AddDays(1) > from)
            from = last.AddDays(1);

        int recorded = 0, missed = 0;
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
                await schedules.MarkMissedAsync(id, date, ct);
                missed++;
            }
            else
            {
                var result = await schedules.RecordRunAsync(id, date, ct);
                if (result.Outcome == RecordRunOutcome.Stopped)
                    break;

                if (result.Outcome == RecordRunOutcome.Recorded)
                {
                    recorded++;
                    runsDone++;
                    logger.LogInformation("Recurring operation {ScheduleId}: the run of {RunDate:yyyy-MM-dd} is recorded as operation {OperationId}.",
                        id, date, result.OperationId);
                }
            }

            from = date.AddDays(1);
        }

        return (recorded, missed);
    }
}