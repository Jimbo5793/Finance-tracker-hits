using System.Text.Json;

namespace FinancialApp.BLL.Models;

public record CreateOperationRequest(
    JsonElement? WalletId,
    JsonElement? Type,
    string? Title,
    JsonElement? Amount,
    string? Date,
    JsonElement? CategoryId = null,
    JsonElement? SubcategoryId = null,
    JsonElement? Mandatory = null,
    string? Comment = null,
    JsonElement? TaxAmount = null);