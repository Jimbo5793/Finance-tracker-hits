using FinancialApp.DB.Entities;

namespace FinancialApp.DAL.Repositories;

public interface IPlanRepository
{
    /// <summary>The user's plan of the month (first day) with its items, or null if there is none.</summary>
    Task<Plan?> GetAsync(int userId, DateOnly month, CancellationToken ct = default);

    /// <summary>All plans of the user with their items, newest month first.</summary>
    Task<IReadOnlyList<Plan>> GetAllAsync(int userId, CancellationToken ct = default);

    /// <summary>
    /// Applies <paramref name="change"/> to the user's plan of the month, creating the plan first if there is none,
    /// and saves it with an audit log entry in one transaction.
    /// </summary>
    Task SaveAsync(int userId, DateOnly month, Action<Plan> change, object auditData,
        CancellationToken ct = default, string action = AuditActions.PlanUpdated);
}
