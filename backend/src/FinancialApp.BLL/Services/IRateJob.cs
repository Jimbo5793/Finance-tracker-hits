using FinancialApp.DB.Entities;

namespace FinancialApp.BLL.Services;

public interface IRateJob
{
    /// <summary>
    /// Gets today's rates for every currency in the currencies table and saves them, replacing the values
    /// already saved for that day. Tries again after a delay when the rate provider fails or sends an
    /// incomplete batch. Nothing is saved unless every currency has a rate above 0.
    /// The run is always recorded and returned, also when it failed.
    /// </summary>
    Task<RateJobRun> RunAsync(CancellationToken ct = default);
}
