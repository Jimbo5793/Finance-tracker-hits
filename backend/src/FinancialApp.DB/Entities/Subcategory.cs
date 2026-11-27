namespace FinancialApp.DB.Entities;

public class Subcategory
{
    public int Id { get; set; }
    public int ParentId { get; set; }
    public string Name { get; set; } = "";
    public bool IsMandatory { get; set; }

    public Category? Parent { get; set; }
}