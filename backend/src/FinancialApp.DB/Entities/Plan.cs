namespace FinancialApp.DB.Entities;

/// <summary>The budget plan of one user for one month. A user has at most one plan per month.</summary>
public class Plan
{
    public int Id { get; set; }
    public int UserId { get; set; }
    /// <summary>The first day of the month.</summary>
    public DateOnly Month { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public User? User { get; set; }
    public List<PlanItem> Items { get; set; } = [];
}
