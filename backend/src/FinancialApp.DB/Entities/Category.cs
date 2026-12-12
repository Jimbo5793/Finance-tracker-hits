namespace FinancialApp.DB.Entities;

public class Category
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = "";
    public string Icon { get; set; } = "";
    public string Kind { get; set; } = CategoryKinds.Expense;
    /// <summary>Position in the user's list, 1 first. A new category goes to the end.</summary>
    public int SortOrder { get; set; }

    public User? User { get; set; }
    public List<Subcategory> Subcategories { get; set; } = [];
}