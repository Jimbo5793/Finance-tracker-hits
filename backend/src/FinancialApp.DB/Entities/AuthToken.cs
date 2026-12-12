namespace FinancialApp.DB.Entities;

public class AuthToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public Guid Jti { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    /// <summary>The last call made with this token. The session ends after the idle timeout without calls.</summary>
    public DateTime LastUsedAt { get; set; }

    public User? User { get; set; }
}