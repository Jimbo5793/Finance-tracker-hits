using FinancialApp.DB.Entities;

namespace FinancialApp.DAL.Repositories;

public interface IWalletRepository
{
    /// <summary>Wallets of one user, oldest first.</summary>
    Task<IReadOnlyList<Wallet>> GetByUserAsync(int userId, CancellationToken ct = default);

    /// <summary>Names of the user's wallets. Case-insensitive, like the database column.</summary>
    Task<IReadOnlySet<string>> GetNamesAsync(int userId, CancellationToken ct = default);

    /// <summary>True only if the wallet exists and belongs to this user.</summary>
    Task<bool> ExistsForUserAsync(int walletId, int userId, CancellationToken ct = default);

    /// <summary>The wallet if it belongs to this user, otherwise null.</summary>
    Task<Wallet?> GetForUserAsync(int walletId, int userId, CancellationToken ct = default);

    /// <summary>Operations of the wallet, counting transfers it sent and transfers it received.</summary>
    Task<int> CountOperationsAsync(int walletId, CancellationToken ct = default);

    /// <summary>
    /// Saves the new name, currency and starting balance with an audit log entry holding the old and the new values, in one transaction.
    /// Throws <see cref="WalletNameTakenException"/> if the user already has a wallet with that name.
    /// </summary>
    Task UpdateWithAuditAsync(Wallet old, string name, string currency, decimal startingBalance, CancellationToken ct = default);

    /// <summary>
    /// Deletes the wallet and writes an audit log entry with its values, in one transaction, but only while it has
    /// no operations (checked in the same transaction). False, and nothing changed, when it has operations or is gone.
    /// </summary>
    Task<bool> DeleteWithAuditAsync(Wallet wallet, CancellationToken ct = default);

    /// <summary>
    /// Saves the wallet and its audit log entry in one transaction: either both are saved or neither.
    /// Throws <see cref="WalletNameTakenException"/> if the name is already used by this user.
    /// </summary>
    Task CreateWithAuditAsync(Wallet wallet, CancellationToken ct = default);
}
