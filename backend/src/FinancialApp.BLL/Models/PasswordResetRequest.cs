namespace FinancialApp.BLL.Models;

public record PasswordResetRequest(string? Email);

public record PasswordResetResponse(string Message, string Email, DateTime ExpiresAt);

public enum PasswordResetOutcome { Sent, Invalid, NotRegistered, EmailFailed }

public record PasswordResetResult(
    PasswordResetOutcome Outcome,
    PasswordResetResponse? Response = null,
    IReadOnlyDictionary<string, string[]>? Errors = null)
{
    public static PasswordResetResult Sent(PasswordResetResponse response) => new(PasswordResetOutcome.Sent, response);
    public static PasswordResetResult Invalid(IReadOnlyDictionary<string, string[]> errors) => new(PasswordResetOutcome.Invalid, null, errors);
    public static PasswordResetResult NotRegistered() => new(PasswordResetOutcome.NotRegistered);
    public static PasswordResetResult EmailFailed() => new(PasswordResetOutcome.EmailFailed);
}