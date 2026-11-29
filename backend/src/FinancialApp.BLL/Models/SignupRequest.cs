namespace FinancialApp.BLL.Models;

/// <summary>Body of POST /auth/signup. Any other fields are ignored.</summary>
public record SignupRequest(string? Email, string? Username, string? Password)
{
    /// <summary>Without the password: ASP.NET writes action arguments to the trace log.</summary>
    public override string ToString() => $"SignupRequest {{ Email = {Email}, Username = {Username}, Password = *** }}";
}

/// <summary>The code is never in the answer; it is only sent by email.</summary>
public record SignupResponse(string Message, string Email, string Username, DateTime ExpiresAt);

public enum SignupOutcome { Pending, Invalid, EmailFailed }

public record SignupResult(
    SignupOutcome Outcome,
    SignupResponse? Response = null,
    IReadOnlyDictionary<string, string[]>? Errors = null)
{
    public static SignupResult Pending(SignupResponse response) => new(SignupOutcome.Pending, response);
    public static SignupResult Invalid(IReadOnlyDictionary<string, string[]> errors) => new(SignupOutcome.Invalid, null, errors);
    public static SignupResult EmailFailed() => new(SignupOutcome.EmailFailed);
}
