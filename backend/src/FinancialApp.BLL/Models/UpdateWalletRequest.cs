using System.Text.Json;

namespace FinancialApp.BLL.Models;

/// <summary>A value that is not sent (null) stays as it is.</summary>
public record UpdateWalletRequest(string? Name, string? Currency, JsonElement? StartingBalance);
