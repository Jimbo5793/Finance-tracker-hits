using FinancialApp.DB.Entities;

namespace FinancialApp.DAL.Repositories;

public enum RecordRunOutcome
{
    Recorded,
    AlreadyDone,
    Stopped,
}

public record RecordRunResult(RecordRunOutcome Outcome, int? OperationId = null);

public interface IRecurringOperationRepository
{
    Task CreateWithAuditAsync(RecurringOperation recurring, CancellationToken ct = default);
    Task<IReadOnlyList<RecurringOperation>> ListForUserAsync(int userId, CancellationToken ct = default);
    Task<RecurringOperation?> SetActiveWithAuditAsync(int id, int userId, bool active, CancellationToken ct = default);
    Task<bool> DeleteWithAuditAsync(int id, int userId, CancellationToken ct = default);
    Task<IReadOnlyList<int>> GetDueIdsAsync(DateOnly dueThrough, CancellationToken ct = default);
    Task<RecurringOperation?> GetAsync(int id, CancellationToken ct = default);
    Task<RecordRunResult> RecordRunAsync(int id, DateOnly runDate, CancellationToken ct = default);
    Task MarkMissedAsync(int id, DateOnly runDate, CancellationToken ct = default);
}