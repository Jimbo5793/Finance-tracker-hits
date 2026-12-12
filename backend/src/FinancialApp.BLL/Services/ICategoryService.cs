using FinancialApp.BLL.Models;

namespace FinancialApp.BLL.Services;

public interface ICategoryService
{
    Task<GetCategoriesResult> GetForUserAsync(int userId, string? kind, CancellationToken ct = default);

    Task<CreateCategoryResult> CreateAsync(int userId, CreateCategoryRequest request, CancellationToken ct = default);

    /// <summary>
    /// Renames a category (its operations keep their amounts and show the new name). An empty name, or the name of another
    /// category of the same kind of this user, is an error on "name". Another user's category: not found.
    /// </summary>
    Task<ServiceResult<CategoryDto>> UpdateAsync(int userId, int categoryId, UpdateCategoryRequest request, CancellationToken ct = default);

    /// <summary>
    /// Puts the listed categories in the sent order. They take the places they already have in the list, so a list of only
    /// the expense categories leaves the income categories where they are. Each must be the user's and appear once;
    /// otherwise an error on "categoryIds" and nothing changes. Answers the whole list in the new order.
    /// </summary>
    Task<ServiceResult<IReadOnlyList<CategoryTreeDto>>> ReorderAsync(int userId, ReorderCategoriesRequest request, CancellationToken ct = default);

    /// <summary>
    /// Deletes a category that no operation uses and that has no subcategories; it is gone from the list and from the plans.
    /// Otherwise refused with the reason (how many operations or subcategories), and it stays. Another user's: not found.
    /// </summary>
    Task<ServiceResult<bool>> DeleteAsync(int userId, int categoryId, CancellationToken ct = default);

    Task<CreateSubcategoryResult> CreateSubcategoryAsync(
        int userId, int parentId, CreateSubcategoryRequest request, CancellationToken ct = default);
}