using FinancialApp.DB;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.DAL.Repositories;

public class RecurringRunIssueRepository(AppDbContext db) : IRecurringRunIssueRepository
{
    public Task<RecurringRunIssue?> GetAsync(int scheduleId, DateOnly runDate, CancellationToken ct = default) =>
        db.RecurringRunIssues.AsNoTracking()
            .FirstOrDefaultAsync(i => i.RecurringOperationId == scheduleId && i.RunDate == runDate, ct);

    public Task SaveAsync(
        int scheduleId, DateOnly runDate, string status, int attempts, string? error, CancellationToken ct = default) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
                                                 INSERT INTO recurring_run_issues (recurring_operation_id, run_date, status, attempts, error)
                                                 VALUES ({scheduleId}, {runDate}, {status}, {attempts}, {error})
                                                 ON CONFLICT (recurring_operation_id, run_date) DO UPDATE
                                                 SET status = EXCLUDED.status, attempts = EXCLUDED.attempts, error = EXCLUDED.error, updated_at = now()
                                                 """, ct);

    public Task ResolveAsync(int scheduleId, DateOnly runDate, CancellationToken ct = default) =>
        db.RecurringRunIssues
            .Where(i => i.RecurringOperationId == scheduleId && i.RunDate == runDate && i.Status != RunIssueStatuses.Resolved)
            .ExecuteUpdateAsync(s => s
                .SetProperty(i => i.Status, RunIssueStatuses.Resolved)
                .SetProperty(i => i.UpdatedAt, DateTime.UtcNow), ct);
}