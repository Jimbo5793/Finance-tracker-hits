namespace FinancialApp.BLL.Models;

public record CategoryTreeDto(int Id, string Name, string Icon, string Kind, IReadOnlyList<SubcategoryDto> Subcategories);
public record SubcategoryDto(int Id, int ParentId, string Name, bool? Mandatory);