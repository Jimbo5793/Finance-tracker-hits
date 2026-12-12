using FinancialApp.API.Auth;
using FinancialApp.BLL.Models;
using FinancialApp.BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace FinancialApp.API.Controllers;

[ApiController]
[Authorize]
[Route("categories")]
public class CategoriesController(ICategoryService service) : ControllerBase
{
    /// <summary>
    /// Categories of the logged-in user, in the user's order (new ones at the end). Empty list if they have none.
    /// ?kind=income or ?kind=expense returns only that kind; no kind returns all.
    /// Any other kind is a 400 naming the kind field.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CategoryTreeDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<CategoryTreeDto>>> Get([FromQuery] string? kind, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var result = await service.GetForUserAsync(userId.Value, kind, ct);
        if (!result.Succeeded)
            return ValidationProblem(ToModelState(result.Errors));

        return Ok(result.Categories);
    }

    /// <summary>
    /// Creates a category for the logged-in user. 201 with the new category,
    /// or 400 with an "errors" object naming each wrong field. Nothing is saved on 400.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<CategoryDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CategoryDto>> Create(
        // All validation happens in CategoryService, so every error names its field the same way.
        [FromBody, ValidateNever] CreateCategoryRequest request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var result = await service.CreateAsync(userId.Value, request, ct);
        if (!result.Succeeded)
            return ValidationProblem(ToModelState(result.Errors));

        return StatusCode(StatusCodes.Status201Created, result.Category);
    }
    
    /// <summary>
    /// Puts categories in a new order, { "categoryIds": [3, 1, 2] }. The listed ones take the places they already have,
    /// so sending only the expense categories leaves the income ones where they are. 200 with the whole list in the new
    /// order; 400 naming "categoryIds" for an id that is not the user's, twice, or an empty list (nothing changes).
    /// </summary>
    [HttpPut("order")]
    [ProducesResponseType<IReadOnlyList<CategoryTreeDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<CategoryTreeDto>>> Reorder(
        [FromBody, ValidateNever] ReorderCategoriesRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return this.ToActionResult(await service.ReorderAsync(userId.Value, request, ct));
    }

    /// <summary>
    /// Renames a category, { "name": "Groceries" } (an "icon" can be sent too). Its operations keep their amounts and show
    /// the new name. 200 with the category, 400 naming "name" (empty, or another category of the same kind has it),
    /// 404 for a category that is not the user's.
    /// </summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<CategoryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryDto>> Update(int id, [FromBody, ValidateNever] UpdateCategoryRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return this.ToActionResult(await service.UpdateAsync(userId.Value, id, request, ct));
    }

    /// <summary>
    /// Deletes a category without operations and without subcategories (204). It is gone from the list and from the plans.
    /// Used by operations, or with subcategories: 409 with the reason, and it stays. Another user's category: 404.
    /// </summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var result = await service.DeleteAsync(userId.Value, id, ct);
        return result.Status == ResultStatus.Ok ? NoContent() : this.ToActionResult(result);
    }

    [HttpPost("{parentId}/subcategories")]
    [ProducesResponseType<SubcategoryDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SubcategoryDto>> CreateSubcategory(
        int parentId,
        [FromBody, ValidateNever] CreateSubcategoryRequest request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var result = await service.CreateSubcategoryAsync(userId.Value, parentId, request, ct);
        if (!result.Succeeded)
            return ValidationProblem(ToModelState(result.Errors));

        return StatusCode(StatusCodes.Status201Created, result.Subcategory);
    }

    private static ModelStateDictionary ToModelState(IReadOnlyDictionary<string, string[]> errors)
    {
        var modelState = new ModelStateDictionary();
        foreach (var (field, messages) in errors)
            foreach (var message in messages)
                modelState.AddModelError(field, message);
        return modelState;
    }
}
