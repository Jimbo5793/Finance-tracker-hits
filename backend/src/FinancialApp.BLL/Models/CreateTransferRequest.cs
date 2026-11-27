using System.Text.Json;

namespace FinancialApp.BLL.Models;

public record CreateTransferRequest(
    JsonElement? WalletId,
    JsonElement? ToWalletId,
    string? Title,
    JsonElement? Amount,
    string? Date,
    string? Comment = null);