using System.Globalization;
using System.Text;
using System.Text.Json;
using FinancialApp.BLL.Models;
using FinancialApp.DAL.Repositories;
using FinancialApp.DB.Entities;

namespace FinancialApp.BLL.Services;

public class CategoryService(ICategoryRepository categories) : ICategoryService
{
    public const int MaxNameLength = 30;
    public const int MaxIconLength = 50;

    public async Task<GetCategoriesResult> GetForUserAsync(int userId, string? kind, CancellationToken ct = default)
    {
        string? filter = null;
        if (!string.IsNullOrWhiteSpace(kind))
        {
            filter = FindKind(kind);
            if (filter is null)
                return GetCategoriesResult.Invalid(new Dictionary<string, string[]>
                {
                    ["kind"] = [NotAllowedKindMessage(kind)],
                });
        }

        var list = await categories.GetByUserAsync(userId, filter, ct);
        return GetCategoriesResult.Found(list.Select(ToTree).ToList());
    }

    public async Task<CreateCategoryResult> CreateAsync(int userId, CreateCategoryRequest request, CancellationToken ct = default)
    {
        var errors = new Dictionary<string, List<string>>();
        void Fail(string field, string message) => AddError(errors, field, message);

        var kind = ValidateKind(request.Kind, Fail);
        var icon = ValidateIcon(request.Icon, Fail);
        var name = ValidateName(request.Name, Fail);

        if (name is not null && kind is not null && await categories.NameExistsAsync(userId, kind, name, ct))
            Fail("name", NameTakenMessage(name, kind));

        if (errors.Count > 0)
            return CreateCategoryResult.Invalid(ToArrays(errors));

        var category = new Category
        {
            UserId = userId,
            Name = name!,
            Icon = icon!,
            Kind = kind!,
        };

        try
        {
            await categories.CreateWithAuditAsync(category, ct);
        }
        catch (CategoryNameTakenException)
        {
            Fail("name", NameTakenMessage(category.Name, category.Kind));
            return CreateCategoryResult.Invalid(ToArrays(errors));
        }

        return CreateCategoryResult.Created(new CategoryDto(category.Id, category.Name, category.Icon, category.Kind));
    }

    public const string NotFoundMessage = "Category not found.";

    public async Task<ServiceResult<CategoryDto>> UpdateAsync(
        int userId, int categoryId, UpdateCategoryRequest request, CancellationToken ct = default)
    {
        var category = await categories.GetForUserAsync(categoryId, userId, ct);
        if (category is null)
            return ServiceResult<CategoryDto>.NotFound(NotFoundMessage);

        var errors = new FieldErrors();
        var name = ValidateName(request.Name, errors.Add);
        var icon = request.Icon is null ? category.Icon : ValidateIcon(request.Icon, errors.Add);

        // The same name in another case is a rename of this category, not a clash with another one.
        if (name is not null && !string.Equals(name, category.Name, StringComparison.OrdinalIgnoreCase)
            && await categories.NameExistsAsync(userId, category.Kind, name, ct))
            errors.Add("name", NameTakenMessage(name, category.Kind));

        if (errors.Any)
            return ServiceResult<CategoryDto>.Invalid(errors.ToDictionary());

        try
        {
            await categories.UpdateWithAuditAsync(category, name!, icon!, ct);
        }
        catch (CategoryNameTakenException)
        {
            return ServiceResult<CategoryDto>.Invalid("name", NameTakenMessage(name!, category.Kind));
        }

        return ServiceResult<CategoryDto>.Ok(new CategoryDto(category.Id, name!, icon!, category.Kind));
    }

    public async Task<ServiceResult<IReadOnlyList<CategoryTreeDto>>> ReorderAsync(
        int userId, ReorderCategoriesRequest request, CancellationToken ct = default)
    {
        const string field = "categoryIds";
        if (request.CategoryIds is not { ValueKind: JsonValueKind.Array } array || array.GetArrayLength() == 0)
            return ServiceResult<IReadOnlyList<CategoryTreeDto>>.Invalid(field, "Send the category ids in the new order, as a list.");

        var own = (await categories.GetByUserAsync(userId, null, ct)).Select(c => c.Id).ToHashSet();
        var ids = new List<int>();
        var errors = new FieldErrors();
        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Number || !item.TryGetInt32(out var id))
                errors.Add(field, "Every category id must be a whole number.");
            else if (!own.Contains(id))
                errors.Add(field, $"Category {id} not found.");
            else if (ids.Contains(id))
                errors.Add(field, $"Category {id} is in the list twice.");
            else
                ids.Add(id);
        }
        if (errors.Any)
            return ServiceResult<IReadOnlyList<CategoryTreeDto>>.Invalid(errors.ToDictionary());

        await categories.ReorderWithAuditAsync(userId, ids, ct);

        var list = await categories.GetByUserAsync(userId, null, ct);
        return ServiceResult<IReadOnlyList<CategoryTreeDto>>.Ok(list.Select(ToTree).ToList());
    }

    public async Task<ServiceResult<bool>> DeleteAsync(int userId, int categoryId, CancellationToken ct = default)
    {
        var category = await categories.GetForUserAsync(categoryId, userId, ct);
        if (category is null)
            return ServiceResult<bool>.NotFound(NotFoundMessage);

        var uses = await categories.CountUsesAsync(category.Id, ct);
        if (uses == (0, 0) && await categories.DeleteWithAuditAsync(category, ct))
            return ServiceResult<bool>.Ok(true);

        // Something started using it in between, or it was deleted by a parallel request.
        uses = await categories.CountUsesAsync(category.Id, ct);
        if (uses.Operations > 0)
            return ServiceResult<bool>.Refused(
                $"\"{category.Name}\" cannot be deleted because the category has {Count(uses.Operations, "operation")}.");
        if (uses.Subcategories > 0)
            return ServiceResult<bool>.Refused(
                $"\"{category.Name}\" cannot be deleted because the category has {Count(uses.Subcategories, "subcategory", "subcategories")}.");
        return ServiceResult<bool>.NotFound(NotFoundMessage);
    }

    private static string Count(int n, string one, string? many = null) => n == 1 ? $"1 {one}" : $"{n} {many ?? one + "s"}";

    public async Task<CreateSubcategoryResult> CreateSubcategoryAsync(
        int userId, int parentId, CreateSubcategoryRequest request, CancellationToken ct = default)
    {
        var errors = new Dictionary<string, List<string>>();
        void Fail(string field, string message) => AddError(errors, field, message);

        var parent = await categories.GetForUserAsync(parentId, userId, ct);
        if (parent is null)
            Fail("parentId", "Parent category not found.");

        var name = ValidateName(request.Name, Fail);
        var mandatory = ValidateMandatory(request.Mandatory, parent?.Kind, Fail);

        if (name is not null && parent is not null && await categories.SubcategoryNameExistsAsync(parent.Id, name, ct))
            Fail("name", SubcategoryNameTakenMessage(name, parent));

        if (errors.Count > 0)
            return CreateSubcategoryResult.Invalid(ToArrays(errors));

        var subcategory = new Subcategory
        {
            ParentId = parent!.Id,
            Name = name!,
            IsMandatory = mandatory ?? false,
        };

        try
        {
            await categories.CreateSubcategoryWithAuditAsync(subcategory, userId, ct);
        }
        catch (SubcategoryNameTakenException)
        {
            Fail("name", SubcategoryNameTakenMessage(subcategory.Name, parent));
            return CreateSubcategoryResult.Invalid(ToArrays(errors));
        }

        return CreateSubcategoryResult.Created(ToSubcategoryDto(subcategory, parent.Kind));
    }

    private static void AddError(Dictionary<string, List<string>> errors, string field, string message)
    {
        if (!errors.TryGetValue(field, out var list)) errors[field] = list = [];
        list.Add(message);
    }

    private static Dictionary<string, string[]> ToArrays(Dictionary<string, List<string>> errors) =>
        errors.ToDictionary(e => e.Key, e => e.Value.ToArray());

    private static string? ValidateKind(string? value, Action<string, string> fail)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            fail("kind", $"Kind is required. Allowed kinds: {string.Join(", ", CategoryKinds.All)}.");
            return null;
        }

        var kind = FindKind(value);
        if (kind is null)
            fail("kind", NotAllowedKindMessage(value));
        return kind;
    }


    private static bool? ValidateMandatory(JsonElement? value, string? parentKind, Action<string, string> fail)
    {
        bool? flag;
        switch (value?.ValueKind)
        {
            case null or JsonValueKind.Undefined or JsonValueKind.Null:
                flag = null;
                break;
            case JsonValueKind.True or JsonValueKind.False:
                flag = value.Value.GetBoolean();
                break;
            default:
                fail("mandatory", "Mandatory must be true or false.");
                return null;
        }

        if (parentKind == CategoryKinds.Income)
        {
            if (flag == true)
                fail("mandatory", "Only subcategories of expense categories can be mandatory.");
            return null;
        }

        return flag ?? false;
    }

    private static string? ValidateIcon(string? value, Action<string, string> fail)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            fail("icon", "Icon is required.");
            return null;
        }

        var icon = value.Trim();
        if (icon.Length > MaxIconLength || !IsSingleEmoji(icon))
            fail("icon", "Icon must be a single emoji.");
        return icon;
    }
    
    private static bool IsSingleEmoji(string value)
    {
        if (new StringInfo(value).LengthInTextElements != 1)
            return false;

        return Rune.GetUnicodeCategory(Rune.GetRuneAt(value, 0)) == UnicodeCategory.OtherSymbol
               || value.Contains('\uFE0F');
    }

    private static string? ValidateName(string? value, Action<string, string> fail)
    {
        if (string.IsNullOrEmpty(value))
        {
            fail("name", "Name is required.");
            return null;
        }

        var name = value.Trim();
        if (name.Length == 0)
        {
            fail("name", "Name cannot be only spaces.");
            return null;
        }
        if (name.Length > MaxNameLength)
        {
            fail("name", $"Name can be at most {MaxNameLength} characters.");
            return null;
        }
        return name;
    }

    private static string? FindKind(string value) =>
        CategoryKinds.All.FirstOrDefault(k => string.Equals(k, value.Trim(), StringComparison.OrdinalIgnoreCase));

    private static string NotAllowedKindMessage(string value) =>
        $"\"{value}\" is not an allowed kind. Allowed kinds: {string.Join(", ", CategoryKinds.All)}.";

    private static string NameTakenMessage(string name, string kind) =>
        $"You already have an {kind} category called \"{name}\".";

    private static string SubcategoryNameTakenMessage(string name, Category parent) =>
        $"\"{name}\" already exists in {parent.Name}. Choose a different name.";

    private static CategoryTreeDto ToTree(Category c) => new(
        c.Id, c.Name, c.Icon, c.Kind,
        c.Subcategories.Select(s => ToSubcategoryDto(s, c.Kind)).ToList());

    private static SubcategoryDto ToSubcategoryDto(Subcategory s, string parentKind) =>
        new(s.Id, s.ParentId, s.Name, parentKind == CategoryKinds.Income ? null : s.IsMandatory);
}