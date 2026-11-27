namespace FinancialApp.BLL.Models;

public record CreateSubcategoryResult(SubcategoryDto? Subcategory, IReadOnlyDictionary<string, string[]> Errors)
{
    public bool Succeeded => Subcategory is not null;

    public static CreateSubcategoryResult Created(SubcategoryDto subcategory) =>
        new(subcategory, new Dictionary<string, string[]>());

    public static CreateSubcategoryResult Invalid(IReadOnlyDictionary<string, string[]> errors) => new(null, errors);
}