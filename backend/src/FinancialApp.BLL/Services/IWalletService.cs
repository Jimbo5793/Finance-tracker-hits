using FinancialApp.BLL.Models;

namespace FinancialApp.BLL.Services;

public interface IWalletService
{
    Task<IReadOnlyList<WalletDto>> GetForUserAsync(int userId, CancellationToken ct = default);

    /// <summary>
    /// The total of all wallets in the primary currency. Refused when the user has no primary currency,
    /// or when a wallet's currency has no rate (a total without that wallet would be wrong).
    /// </summary>
    Task<ServiceResult<WalletTotalDto>> GetTotalAsync(int userId, CancellationToken ct = default);

    Task<CreateWalletResult> CreateAsync(int userId, CreateWalletRequest request, CancellationToken ct = default);
}
