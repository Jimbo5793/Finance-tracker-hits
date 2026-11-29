namespace FinancialApp.BLL.Models;

public enum DeleteOperationOutcome { Deleted, NotFound, NotDeletable }

/// <summary>Deleted, "not found" (no such operation for this user), or why it cannot be deleted (a previous month).</summary>
public record DeleteOperationResult(DeleteOperationOutcome Outcome, string? Message = null)
{
    public static DeleteOperationResult Deleted() => new(DeleteOperationOutcome.Deleted);
    public static DeleteOperationResult NotFound() => new(DeleteOperationOutcome.NotFound);
    public static DeleteOperationResult NotDeletable(string message) => new(DeleteOperationOutcome.NotDeletable, message);
}
