namespace FinancialApp.DB.Entities;

/// <summary>
/// A code that lets someone set a new password. At most one per email: asking again replaces it with a new code.
/// The code is never stored in plain text.
/// </summary>
public class PasswordResetCode
{
    /// <summary>After this many wrong codes the code is dead and a new one must be asked for.</summary>
    public const int MaxFailedAttempts = 5;

    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string CodeHash { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    /// <summary>When the new password was saved with this code. Null means the code is not used yet.</summary>
    public DateTime? UsedAt { get; set; }
    public int FailedAttempts { get; set; }
    public DateTime CreatedAt { get; set; }
}