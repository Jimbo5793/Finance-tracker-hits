using FinancialApp.DB.Entities;

namespace FinancialApp.DAL.Repositories;

public interface IOperationRepository
{
    Task<IReadOnlyDictionary<int, decimal>> GetNetByWalletAsync(IReadOnlyCollection<int> walletIds, CancellationToken ct = default);
    Task CreateWithAuditAsync(Operation operation, int userId, CancellationToken ct = default);
    Task<IReadOnlyList<Operation>> GetForUserAsync(
        int userId, int? walletId, string? type, int limit, int offset, CancellationToken ct = default);
    Task<IReadOnlyDictionary<int, string>> GetWalletCurrenciesAsync(
        int userId, IReadOnlyCollection<int> walletIds, CancellationToken ct = default);
}