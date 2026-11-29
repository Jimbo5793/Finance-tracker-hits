namespace FinancialApp.DB.Entities;

/// <summary>
/// A sign-up that waits for its email to be verified. At most one per email: signing up again replaces it
/// with a new code. Neither the password nor the code is stored in plain text.
/// </summary>
public class PendingSignup
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string CodeHash { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
}
