namespace FinancialApp.BLL.Models;

/// <summary>Body of POST /auth/verify. Any other fields are ignored.</summary>
public record VerifySignupRequest(string? Email, string? Code)
{
    /// <summary>Without the code: ASP.NET writes action arguments to the trace log.</summary>
    public override string ToString() => $"VerifySignupRequest {{ Email = {Email}, Code = *** }}";
}

public record VerifiedUserDto(int Id, string Email, string Username);

public enum VerifyOutcome { Created, Invalid, WrongCode, Expired, NoPendingSignup }

public record VerifySignupResult(
    VerifyOutcome Outcome,
    VerifiedUserDto? User = null,
    IReadOnlyDictionary<string, string[]>? Errors = null,
    int? TriesLeft = null)
{
    public static VerifySignupResult Created(VerifiedUserDto user) => new(VerifyOutcome.Created, user);
    public static VerifySignupResult Invalid(IReadOnlyDictionary<string, string[]> errors) => new(VerifyOutcome.Invalid, null, errors);
    public static VerifySignupResult WrongCode(int triesLeft, string message) =>
        new(VerifyOutcome.WrongCode, null, new Dictionary<string, string[]> { ["code"] = [message] }, triesLeft);
    public static VerifySignupResult Expired() => new(VerifyOutcome.Expired);
    public static VerifySignupResult NoPendingSignup() => new(VerifyOutcome.NoPendingSignup);
}
