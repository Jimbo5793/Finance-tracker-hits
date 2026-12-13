namespace FinancialApp.BLL.Models;

public record ConfirmPasswordResetRequest(string? Email, string? Code, string? NewPassword)
{
    public override string ToString() => $"ConfirmPasswordResetRequest {{ Email = {Email}, Code = ***, NewPassword = *** }}";
}

public enum ConfirmResetOutcome { CodeAccepted, PasswordChanged, Invalid, WrongCode, Expired, AlreadyUsed, NoRequest }

public record ConfirmPasswordResetResult(
    ConfirmResetOutcome Outcome,
    string? Message = null,
    IReadOnlyDictionary<string, string[]>? Errors = null,
    int? TriesLeft = null)
{
    public static ConfirmPasswordResetResult CodeAccepted() =>
        new(ConfirmResetOutcome.CodeAccepted, "Recovery code accepted.");
    public static ConfirmPasswordResetResult PasswordChanged() =>
        new(ConfirmResetOutcome.PasswordChanged, "Your password was changed. Log in with the new password.");
    public static ConfirmPasswordResetResult Invalid(IReadOnlyDictionary<string, string[]> errors) =>
        new(ConfirmResetOutcome.Invalid, Errors: errors);
    public static ConfirmPasswordResetResult WrongCode(int triesLeft, string message) =>
        new(ConfirmResetOutcome.WrongCode, Errors: new Dictionary<string, string[]> { ["code"] = [message] }, TriesLeft: triesLeft);
    public static ConfirmPasswordResetResult Expired() => new(ConfirmResetOutcome.Expired);
    public static ConfirmPasswordResetResult AlreadyUsed() => new(ConfirmResetOutcome.AlreadyUsed);
    public static ConfirmPasswordResetResult NoRequest() => new(ConfirmResetOutcome.NoRequest);
}