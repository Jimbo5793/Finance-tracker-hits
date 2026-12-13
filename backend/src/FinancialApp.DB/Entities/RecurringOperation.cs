namespace FinancialApp.DB.Entities;

public class RecurringOperation
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int WalletId { get; set; }
    public string Type { get; set; } = OperationTypes.Expense;
    public string Title { get; set; } = "";
    public decimal Amount { get; set; }
    public int? CategoryId { get; set; }
    public int? SubcategoryId { get; set; }
    public bool? IsMandatory { get; set; }
    public string? Comment { get; set; }
    public int DayOfMonth { get; set; }
    public DateOnly StartsOn { get; set; }
    public DateOnly? EndsOn { get; set; }
    public int? MaxRuns { get; set; }
    public bool CountInPlan { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public DateOnly? LastRunOn { get; set; }
    public int RunsDone { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public User? User { get; set; }
    public Wallet? Wallet { get; set; }
    public Category? Category { get; set; }
    public Subcategory? Subcategory { get; set; }

}