namespace FinancialApp.DB.Entities;

/// <summary>
/// A sign-up that waits for its email to be verified. At most one per email: signing up again replaces it
/// with a new code. Neither the password nor the code is stored in plain text.
/// </summary>
public class PendingSignup
{
    /// <summary>After this many wrong codes the pending sign-up is deleted.</summary>
    public const int MaxFailedAttempts = 5;

    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string CodeHash { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public int FailedAttempts { get; set; }
    public DateTime CreatedAt { get; set; }
}
