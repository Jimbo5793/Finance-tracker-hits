namespace FinancialApp.BLL.Models;

/// <summary>Settings for the nightly exchange rate job, section "RateJob".</summary>
public class RateJobOptions
{
    public const string Section = "RateJob";

    /// <summary>False: the job never starts by itself (the tests and local runs without a key use this).</summary>
    public bool Enabled { get; set; } = true;
    /// <summary>
    /// Time of day (UTC) the job runs. The rate provider publishes new rates at 00:00 UTC,
    /// so 00:10 UTC (07:10 in UTC+7) gets the rates of the new day.
    /// </summary>
    public TimeOnly RunAtUtc { get; set; } = new(0, 10);
    public int MaxAttempts { get; set; } = 3;
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromMinutes(10);
}
