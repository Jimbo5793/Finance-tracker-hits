using FinancialApp.DB.Entities;

namespace FinancialApp.DAL.Repositories;

public interface IRateJobRunRepository
{
    Task AddAsync(RateJobRun run, CancellationToken ct = default);
}
