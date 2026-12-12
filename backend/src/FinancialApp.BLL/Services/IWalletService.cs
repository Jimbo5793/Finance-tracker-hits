using FinancialApp.BLL.Models;

namespace FinancialApp.BLL.Services;

public interface IWalletService
{
    Task<IReadOnlyList<WalletDto>> GetForUserAsync(int userId, CancellationToken ct = default);

    /// <summary>
    /// The total of all wallets in the primary currency. Refused when the user has no primary currency.
    /// When a wallet's currency has no rate there is no total, and the wallets that could not be converted are named.
    /// </summary>
    Task<ServiceResult<WalletTotalDto>> GetTotalAsync(int userId, CancellationToken ct = default);

    /// <summary>
    /// Renames the wallet and/or changes its currency. Another user's wallet: not found. A name the user already has
    /// (in any case) is an error on "name". The currency of a wallet with operations cannot change (refused, with the reason).
    /// </summary>
    Task<ServiceResult<WalletDto>> UpdateAsync(int userId, int walletId, UpdateWalletRequest request, CancellationToken ct = default);

    /// <summary>
    /// Deletes a wallet without operations (transfers it received count too). A wallet with operations is refused with
    /// how many it has, and stays. Another user's wallet: not found.
    /// </summary>
    Task<ServiceResult<bool>> DeleteAsync(int userId, int walletId, CancellationToken ct = default);

    Task<CreateWalletResult> CreateAsync(int userId, CreateWalletRequest request, CancellationToken ct = default);
}
