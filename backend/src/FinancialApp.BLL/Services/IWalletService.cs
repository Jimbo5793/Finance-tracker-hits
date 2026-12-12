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

    Task<CreateWalletResult> CreateAsync(int userId, CreateWalletRequest request, CancellationToken ct = default);
}
