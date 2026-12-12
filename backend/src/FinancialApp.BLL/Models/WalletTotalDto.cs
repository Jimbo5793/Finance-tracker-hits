namespace FinancialApp.BLL.Models;

/// <summary>The balance of all the user's wallets together, in the primary currency, with today's rates.</summary>
public record WalletTotalDto(string Currency, decimal Total);
