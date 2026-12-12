namespace FinancialApp.DB.Entities;

/// <summary>
/// The planned amount of one category in a plan: the limit of an expense category, or the expected income of an
/// income category. Null means "not set", which is not the same as 0.
/// </summary>
public class PlanItem
{
    public int Id { get; set; }
    public int PlanId { get; set; }
    public int CategoryId { get; set; }
    public decimal? Amount { get; set; }

    public Plan? Plan { get; set; }
    public Category? Category { get; set; }
}
