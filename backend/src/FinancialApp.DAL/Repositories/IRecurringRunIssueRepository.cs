using FinancialApp.DB.Entities;

namespace FinancialApp.DAL.Repositories;

public interface IRecurringRunIssueRepository
{
    Task<RecurringRunIssue?> GetAsync(int scheduleId, DateOnly runDate, CancellationToken ct = default);
    Task SaveAsync(int scheduleId, DateOnly runDate, string status, int attempts, string? error, CancellationToken ct = default);
    Task ResolveAsync(int scheduleId, DateOnly runDate, CancellationToken ct = default);
}