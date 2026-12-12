using FinancialApp.API.Jobs;
using FinancialApp.BLL.Models;
using FinancialApp.BLL.Services;
using FinancialApp.DAL.Repositories;
using FinancialApp.DB.Entities;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace FinancialApp.API.Tests;

/// <summary>
/// The nightly job that saves the rates (T3FIN-126), one test per check. The rate API is replaced by
/// <see cref="FakeRateProvider"/>, and the clock by a FakeTimeProvider, so 10 minutes between attempts
/// and "2 minutes ahead" take no real time.
/// </summary>
[Collection(ApiCollection.Name)]
public class RateJobTests(ApiFactory api) : IAsyncLifetime
{
    private static readonly string[] Currencies = ["EUR", "GBP", "IDR", "RUB", "USD"];
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    /// <summary>Rates and runs are not per user, so every test starts with empty tables.</summary>
    public Task InitializeAsync() => api.QueryDbAsync(async db =>
    {
        await db.ExchangeRates.ExecuteDeleteAsync();
        await db.RateJobRuns.ExecuteDeleteAsync();
        return 0;
    });

    public Task DisposeAsync() => InitializeAsync();

    // --- Check 1: one row per currency for today ---------------------------------

    [Fact]
    public async Task Run_SavesOneRowPerCurrency_WithTodaysDate()
    {
        var provider = new FakeRateProvider(_ => FullBatch(Today, 1m));

        var run = await RunJobAsync(provider);

        var rows = await RatesAsync();
        Assert.Equal(Currencies, rows.Select(r => r.CurrencyCode));
        Assert.All(rows, r => Assert.Equal(Today, r.RateDate));
        Assert.Equal([0.9m, 0.8m, 18000m, 82m, 1m], rows.Select(r => r.Rate));

        Assert.Equal(RateJobStatuses.Succeeded, run.Status);
        Assert.Equal(1, run.Attempts);
        Assert.Equal(Today, run.RateDate);
        Assert.Null(run.Error);
        Assert.Equal(Currencies, Assert.Single(provider.Requests));
    }

    // --- Check 2: a second run replaces today's values ------------------------------

    [Fact]
    public async Task SecondRun_StillHas5RowsForToday_WithTheNewValues()
    {
        var factor = 1m;
        var provider = new FakeRateProvider(_ => FullBatch(Today, factor));
        await RunJobAsync(provider);
        var firstFetchedAt = (await RatesAsync()).Max(r => r.FetchedAt);

        factor = 2m;
        await RunJobAsync(provider);

        var rows = await RatesAsync();
        Assert.Equal(Currencies, rows.Select(r => r.CurrencyCode));
        Assert.All(rows, r => Assert.Equal(Today, r.RateDate));
        Assert.Equal([1.8m, 1.6m, 36000m, 164m, 2m], rows.Select(r => r.Rate));
        Assert.All(rows, r => Assert.True(r.FetchedAt >= firstFetchedAt));
        Assert.Equal(2, await api.QueryDbAsync(db => db.RateJobRuns.CountAsync()));
    }

    [Fact]
    public async Task Run_DoesNotTouchOtherDays()
    {
        var yesterday = Today.AddDays(-1);
        await RunJobAsync(new FakeRateProvider(_ => FullBatch(yesterday, 1m)));

        await RunJobAsync(new FakeRateProvider(_ => FullBatch(Today, 2m)));

        var rows = await RatesAsync();
        Assert.Equal(10, rows.Count);
        Assert.Equal([0.9m, 0.8m, 18000m, 82m, 1m], rows.Where(r => r.RateDate == yesterday).Select(r => r.Rate));
        Assert.Equal([1.8m, 1.6m, 36000m, 164m, 2m], rows.Where(r => r.RateDate == Today).Select(r => r.Rate));
    }

    // --- Check 3: the adapter fails --------------------------------------------------

    [Fact]
    public async Task AdapterFails_Tries3Times10MinutesApart_LogsTheError_AndKeepsTheOldRates()
    {
        await RunJobAsync(new FakeRateProvider(_ => FullBatch(Today, 1m)));
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var logs = new ListLogger<RateJob>();
        var provider = new FakeRateProvider(_ => throw new RateProviderException(
            "Timeout: the rate provider did not answer within 10 seconds."), time);

        var job = RunJobAsync(provider, time, logs, retryDelay: new RateJobOptions().RetryDelay);
        await WaitForWarningsAsync(logs, 1);                    // attempt 1 failed, now waiting
        time.Advance(TimeSpan.FromMinutes(9));
        await Task.Delay(100);
        Assert.Single(provider.Calls);                          // not before 10 minutes
        time.Advance(TimeSpan.FromMinutes(1));
        await WaitForWarningsAsync(logs, 2);
        time.Advance(TimeSpan.FromMinutes(10));
        var run = await job;

        Assert.Equal(3, provider.Calls.Count);
        Assert.Equal(TimeSpan.FromMinutes(10), provider.Calls[1] - provider.Calls[0]);
        Assert.Equal(TimeSpan.FromMinutes(10), provider.Calls[2] - provider.Calls[1]);

        var error = Assert.Single(logs.Entries, e => e.Level == LogLevel.Error);
        Assert.Contains("failed after 3 attempt(s)", error.Text);
        Assert.Contains("Timeout: the rate provider did not answer within 10 seconds.", error.Text);
        Assert.Equal(2, logs.Entries.Count(e => e.Level == LogLevel.Warning));

        Assert.Equal(RateJobStatuses.Failed, run.Status);
        Assert.Equal(3, run.Attempts);
        Assert.Null(run.RateDate);
        Assert.Contains("Timeout", run.Error);

        // the old rates are still there, unchanged
        Assert.Equal([0.9m, 0.8m, 18000m, 82m, 1m], (await RatesAsync()).Select(r => r.Rate));
    }

    [Fact]
    public async Task ShortenedRetryDelay_IsUsedBetweenAttempts()
    {
        var provider = new FakeRateProvider(_ => throw new HttpRequestException("Connection refused"));

        var run = await RunJobAsync(provider, retryDelay: TimeSpan.FromMilliseconds(200), time: TimeProvider.System);

        Assert.Equal(3, provider.Calls.Count);
        Assert.True(provider.Calls[1] - provider.Calls[0] >= TimeSpan.FromMilliseconds(190));
        Assert.True(provider.Calls[2] - provider.Calls[1] >= TimeSpan.FromMilliseconds(190));
        Assert.Equal("Connection refused", run.Error);
        Assert.Empty(await RatesAsync());
    }

    [Fact]
    public async Task AdapterFailsTwice_ThenWorks_SavesOnTheThirdAttempt()
    {
        var provider = new FakeRateProvider(call => call < 3
            ? throw new RateProviderException("The rate provider answered with HTTP 502.")
            : FullBatch(Today, 1m));

        var run = await RunJobAsync(provider);

        Assert.Equal(RateJobStatuses.Succeeded, run.Status);
        Assert.Equal(3, run.Attempts);
        Assert.Equal(5, (await RatesAsync()).Count);
    }

    // --- Check 4: incomplete batch ------------------------------------------------------

    [Theory]
    [InlineData("RUB", null, "There is no rate for RUB.")]
    [InlineData("RUB", "0", "The rate for RUB must be above 0: 0.")]
    [InlineData("EUR", "-1", "The rate for EUR must be above 0: -1.")]
    public async Task IncompleteBatch_SavesNothing(string currency, string? rate, string problem)
    {
        await RunJobAsync(new FakeRateProvider(_ => FullBatch(Today.AddDays(-1), 1m)));
        var provider = new FakeRateProvider(_ =>
        {
            var rates = FullBatch(Today, 2m).Rates.ToDictionary();
            if (rate is null) rates.Remove(currency);
            else rates[currency] = decimal.Parse(rate);
            return new RateBatch("USD", Today, rates);
        });

        var run = await RunJobAsync(provider);

        Assert.Equal(RateJobStatuses.Failed, run.Status);
        Assert.Equal("Incomplete batch: " + problem, run.Error);
        var rows = await RatesAsync();
        Assert.Equal(5, rows.Count);
        Assert.All(rows, r => Assert.Equal(Today.AddDays(-1), r.RateDate));
    }

    [Fact]
    public async Task ExtraCurrenciesInTheBatch_AreNotSaved()
    {
        var provider = new FakeRateProvider(_ =>
        {
            var rates = FullBatch(Today, 1m).Rates.ToDictionary();
            rates["JPY"] = 155m;
            return new RateBatch("USD", Today, rates);
        });

        await RunJobAsync(provider);

        Assert.Equal(Currencies, (await RatesAsync()).Select(r => r.CurrencyCode));
    }

    // --- Check 5: the schedule ------------------------------------------------------------

    [Fact]
    public async Task Schedule_2MinutesAhead_RunsOnce_AndTheRunIsRecorded()
    {
        // With usable rates saved, the run at startup is skipped and only the schedule calls the provider.
        await SaveRatesAsync(Today.AddDays(-1), 1m);
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var provider = new FakeRateProvider(_ => FullBatch(Today, 1m), time);
        var runAt = TimeOnly.FromDateTime(time.GetUtcNow().UtcDateTime.AddMinutes(2));
        await using var app = api.WithWebHostBuilder(b =>
        {
            b.UseSetting("RateJob:Enabled", "true");
            b.UseSetting("RateJob:RunAtUtc", runAt.ToString("HH:mm:ss"));
            b.ConfigureTestServices(s =>
            {
                s.AddSingleton<IRateProvider>(provider);
                s.AddSingleton<TimeProvider>(time);
            });
        });
        _ = app.Services; // starts the app and with it the job's timer

        time.Advance(TimeSpan.FromMinutes(1));
        await Task.Delay(300);
        Assert.Empty(provider.Calls);
        Assert.Equal(0, await api.QueryDbAsync(db => db.RateJobRuns.CountAsync()));

        time.Advance(TimeSpan.FromMinutes(1));
        await WaitUntilAsync(async () => await api.QueryDbAsync(db => db.RateJobRuns.CountAsync()) == 1);
        await Task.Delay(300); // lets the job start waiting for the next night

        // nothing more until the same time tomorrow
        time.Advance(TimeSpan.FromHours(23));
        await Task.Delay(300);
        Assert.Single(provider.Calls);
        var run = await api.QueryDbAsync(db => db.RateJobRuns.SingleAsync());
        Assert.Equal(RateJobStatuses.Succeeded, run.Status);
        Assert.Equal(Today, run.RateDate);
        Assert.Equal(5, (await RatesAsync()).Count(r => r.RateDate == Today));

        time.Advance(TimeSpan.FromHours(1));
        await WaitUntilAsync(async () => await api.QueryDbAsync(db => db.RateJobRuns.CountAsync()) == 2);
    }

    [Fact]
    public async Task Startup_WithoutRates_RunsOnceAtOnce()
    {
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var provider = new FakeRateProvider(_ => FullBatch(Today, 1m), time);
        await using var app = api.WithWebHostBuilder(b =>
        {
            b.UseSetting("RateJob:Enabled", "true");
            b.UseSetting("RateJob:RunAtUtc", TimeOnly.FromDateTime(time.GetUtcNow().UtcDateTime.AddHours(2)).ToString("HH:mm:ss"));
            b.ConfigureTestServices(s =>
            {
                s.AddSingleton<IRateProvider>(provider);
                s.AddSingleton<TimeProvider>(time);
            });
        });
        _ = app.Services;

        await WaitUntilAsync(async () => await api.QueryDbAsync(db => db.RateJobRuns.CountAsync()) == 1);
        await Task.Delay(300);

        Assert.Single(provider.Calls);
        Assert.Equal(5, (await RatesAsync()).Count);
    }

    [Theory]
    [InlineData("2026-11-29T00:09:59Z", "00:10", "2026-11-29T00:10:00Z")]
    [InlineData("2026-11-29T00:10:00Z", "00:10", "2026-11-30T00:10:00Z")]
    [InlineData("2026-11-29T15:00:00Z", "00:10", "2026-11-30T00:10:00Z")]
    [InlineData("2026-11-30T06:00:00+07:00", "00:10", "2026-11-30T00:10:00Z")]
    [InlineData("2026-12-31T23:59:00Z", "00:10", "2027-01-01T00:10:00Z")]
    public void NextRun_IsTheNextTimeOfDayInUtc(string now, string runAt, string expected)
    {
        var next = NightlyRateJobService.NextRun(DateTimeOffset.Parse(now), TimeOnly.Parse(runAt));

        Assert.Equal(DateTimeOffset.Parse(expected), next);
    }

    [Fact]
    public void Settings_ComeFromAppSettings()
    {
        var o = api.Services.GetRequiredService<IOptions<RateJobOptions>>().Value;

        Assert.False(o.Enabled); // switched off by ApiFactory
        Assert.Equal(new TimeOnly(0, 10), o.RunAtUtc);
        Assert.Equal(3, o.MaxAttempts);
        Assert.Equal(TimeSpan.FromMinutes(10), o.RetryDelay);
    }

    // --- Helpers ----------------------------------------------------------------------------

    private static RateBatch FullBatch(DateOnly date, decimal factor) => new("USD", date, new Dictionary<string, decimal>
    {
        ["EUR"] = 0.9m * factor,
        ["GBP"] = 0.8m * factor,
        ["IDR"] = 18000m * factor,
        ["RUB"] = 82m * factor,
        ["USD"] = 1m * factor,
    });

    private async Task<RateJobRun> RunJobAsync(FakeRateProvider provider, TimeProvider? time = null,
        ListLogger<RateJob>? logs = null, TimeSpan? retryDelay = null)
    {
        using var scope = api.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var job = new RateJob(provider,
            sp.GetRequiredService<ICurrencyRepository>(),
            sp.GetRequiredService<IExchangeRateRepository>(),
            sp.GetRequiredService<IRateJobRunRepository>(),
            Options.Create(new RateJobOptions { RetryDelay = retryDelay ?? TimeSpan.Zero }),
            time ?? TimeProvider.System,
            logs ?? new ListLogger<RateJob>());
        return await job.RunAsync();
    }

    private async Task SaveRatesAsync(DateOnly date, decimal factor)
    {
        using var scope = api.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IExchangeRateRepository>()
            .SaveRatesAsync(date, FullBatch(date, factor).Rates);
    }

    private Task<List<ExchangeRate>> RatesAsync() => api.QueryDbAsync(db =>
        db.ExchangeRates.AsNoTracking().OrderBy(r => r.RateDate).ThenBy(r => r.CurrencyCode).ToListAsync());

    /// <summary>Waits until the job has logged a failed attempt and has started waiting before the next one.</summary>
    private static async Task WaitForWarningsAsync(ListLogger<RateJob> logs, int count)
    {
        await WaitUntilAsync(() => { lock (logs.Entries) return logs.Entries.Count(e => e.Level == LogLevel.Warning) >= count; });
        await Task.Delay(100);
    }

    private static Task WaitUntilAsync(Func<bool> condition) => WaitUntilAsync(() => Task.FromResult(condition()));

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        var until = DateTime.UtcNow.AddSeconds(10);
        while (!await condition())
        {
            if (DateTime.UtcNow > until) throw new TimeoutException("The condition was not met within 10 seconds.");
            await Task.Delay(20);
        }
    }

    /// <summary>Replacement adapter: answers with <c>answer(call number)</c> and remembers when it was called.</summary>
    private class FakeRateProvider(Func<int, RateBatch> answer, TimeProvider? time = null) : IRateProvider
    {
        private readonly TimeProvider _time = time ?? TimeProvider.System;

        public List<DateTimeOffset> Calls { get; } = [];
        public List<string[]> Requests { get; } = [];

        public Task<RateBatch> GetLatestRatesAsync(IReadOnlyCollection<string> currencies, CancellationToken ct = default)
        {
            lock (Calls)
            {
                Calls.Add(_time.GetUtcNow());
                Requests.Add(currencies.ToArray());
            }
            return Task.FromResult(answer(Calls.Count));
        }
    }
}
