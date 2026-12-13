namespace FinancialApp.DB.Entities;

public static class RunIssueStatuses
{
    public const string Retrying = "retrying";
    public const string NeedsCheck = "needs_check";
    public const string Resolved = "resolved";
    public static readonly string[] All = [Retrying, NeedsCheck, Resolved];
}

public class RecurringRunIssue
{
    public const int MaxErrorLength = 300;

    public int Id { get; set; }
    public int RecurringOperationId { get; set; }
    public DateOnly RunDate { get; set; }
    public string Status { get; set; } = RunIssueStatuses.Retrying;
    public int Attempts { get; set; }
    public string? Error { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public RecurringOperation? RecurringOperation { get; set; }
}