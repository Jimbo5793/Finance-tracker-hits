namespace FinancialApp.BLL.Models;

/// <summary>
/// The balance of all the user's wallets together, in the primary currency, with today's rates.
/// When a wallet's currency has no rate, <see cref="Total"/> is null and <see cref="NotConverted"/> names those wallets:
/// a total that leaves a wallet out is never returned.
/// </summary>
public record WalletTotalDto(string Currency, decimal? Total, IReadOnlyList<NotConvertedWalletDto> NotConverted, string? Message);

public record NotConvertedWalletDto(int Id, string Name, string Currency);
