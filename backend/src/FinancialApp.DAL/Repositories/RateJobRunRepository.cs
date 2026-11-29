using FinancialApp.DB;
using FinancialApp.DB.Entities;

namespace FinancialApp.DAL.Repositories;

public class RateJobRunRepository(AppDbContext db) : IRateJobRunRepository
{
    public async Task AddAsync(RateJobRun run, CancellationToken ct = default)
    {
        db.RateJobRuns.Add(run);
        await db.SaveChangesAsync(ct);
    }
}
