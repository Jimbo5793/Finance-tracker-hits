namespace FinancialApp.BLL.Models;

public enum UpdateOperationOutcome { Updated, Invalid, NotFound, WalletNotFound, NotEditable }

/// <summary>
/// The changed operation, the errors per field, "not found" (no such operation for this user), "wallet not found"
/// (the new wallet is not the user's), or why the operation cannot be edited at all (a transfer, or a previous month).
/// </summary>
public record UpdateOperationResult(
    UpdateOperationOutcome Outcome,
    OperationDto? Operation = null,
    IReadOnlyDictionary<string, string[]>? Errors = null,
    string? Message = null)
{
    public static UpdateOperationResult Updated(OperationDto operation) => new(UpdateOperationOutcome.Updated, operation);
    public static UpdateOperationResult Invalid(IReadOnlyDictionary<string, string[]> errors) => new(UpdateOperationOutcome.Invalid, null, errors);
    public static UpdateOperationResult NotFound() => new(UpdateOperationOutcome.NotFound);
    public static UpdateOperationResult WalletNotFound() => new(UpdateOperationOutcome.WalletNotFound);
    public static UpdateOperationResult NotEditable(string message) => new(UpdateOperationOutcome.NotEditable, Message: message);
}
