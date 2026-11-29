namespace FinancialApp.DB.Entities;

/// <summary>One run of the nightly exchange rate job, successful or not.</summary>
public class RateJobRun
{
    public const int MaxErrorLength = 2000;

    public int Id { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime FinishedAt { get; set; }
    /// <summary>One of <see cref="RateJobStatuses"/>.</summary>
    public string Status { get; set; } = "";
    /// <summary>How many times the rate provider was asked (1 to the configured maximum).</summary>
    public int Attempts { get; set; }
    /// <summary>The day the saved rates are for. Null when the run failed.</summary>
    public DateOnly? RateDate { get; set; }
    /// <summary>Why the last attempt failed. Null when the run succeeded.</summary>
    public string? Error { get; set; }
}
