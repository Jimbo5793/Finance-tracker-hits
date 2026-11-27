using System.Text.Json;

namespace FinancialApp.BLL.Models;

public record CreateSubcategoryRequest(string? Name, JsonElement? Mandatory = null);