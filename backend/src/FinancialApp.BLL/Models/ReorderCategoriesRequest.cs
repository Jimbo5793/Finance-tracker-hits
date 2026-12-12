using System.Text.Json;

namespace FinancialApp.BLL.Models;

/// <summary>The category ids in the new order, e.g. all expense categories, or all categories.</summary>
public record ReorderCategoriesRequest(JsonElement? CategoryIds);
