namespace FinancialApp.BLL.Models;

/// <summary>The new name. An icon that is not sent (null) stays as it is.</summary>
public record UpdateCategoryRequest(string? Name, string? Icon);
