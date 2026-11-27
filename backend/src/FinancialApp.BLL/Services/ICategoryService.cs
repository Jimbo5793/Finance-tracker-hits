using FinancialApp.BLL.Models;

namespace FinancialApp.BLL.Services;

public interface ICategoryService
{
    Task<GetCategoriesResult> GetForUserAsync(int userId, string? kind, CancellationToken ct = default);

    Task<CreateCategoryResult> CreateAsync(int userId, CreateCategoryRequest request, CancellationToken ct = default);

    Task<CreateSubcategoryResult> CreateSubcategoryAsync(
        int userId, int parentId, CreateSubcategoryRequest request, CancellationToken ct = default);
}