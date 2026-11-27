namespace FinancialApp.BLL.Models;

/// <summary>Either the category tree, or the errors per field (field name → messages). Never both.</summary>
public record GetCategoriesResult(IReadOnlyList<CategoryTreeDto>? Categories, IReadOnlyDictionary<string, string[]> Errors)
{
    public bool Succeeded => Categories is not null;

    public static GetCategoriesResult Found(IReadOnlyList<CategoryTreeDto> categories) =>
        new(categories, new Dictionary<string, string[]>());

    public static GetCategoriesResult Invalid(IReadOnlyDictionary<string, string[]> errors) => new(null, errors);
}