using FinancialApp.DB.Entities;

namespace FinancialApp.DAL.Repositories;

public interface IRecurringOperationRepository
{
    Task CreateWithAuditAsync(RecurringOperation recurring, CancellationToken ct = default);
    Task<IReadOnlyList<RecurringOperation>> ListForUserAsync(int userId, CancellationToken ct = default);
    Task<RecurringOperation?> SetActiveWithAuditAsync(int id, int userId, bool active, CancellationToken ct = default);
    Task<bool> DeleteWithAuditAsync(int id, int userId, CancellationToken ct = default);
}