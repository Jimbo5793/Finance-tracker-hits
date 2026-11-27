using System.Text.Json;

namespace FinancialApp.BLL.Models;

public record CreateCategoryRequest(string? Name, string? Icon, string? Kind);