using FinancialApp.DB.Entities;

namespace FinancialApp.DAL.Repositories;

public interface IOperationRepository
{
    Task<IReadOnlyDictionary<int, decimal>> GetNetByWalletAsync(IReadOnlyCollection<int> walletIds, CancellationToken ct = default);
    Task CreateWithAuditAsync(Operation operation, int userId, CancellationToken ct = default);

    /// <summary>The operation if it is in one of the user's wallets, otherwise null.</summary>
    Task<Operation?> GetForUserAsync(int id, int userId, CancellationToken ct = default);

    /// <summary>Saves the changed values and an audit log entry with the old and the new values, in one transaction.</summary>
    Task UpdateWithAuditAsync(Operation old, Operation changed, int userId, CancellationToken ct = default);
    Task<IReadOnlyList<Operation>> GetForUserAsync(
        int userId, int? walletId, string? type, int limit, int offset, CancellationToken ct = default);
    Task<IReadOnlyDictionary<int, string>> GetWalletCurrenciesAsync(
        int userId, IReadOnlyCollection<int> walletIds, CancellationToken ct = default);
}