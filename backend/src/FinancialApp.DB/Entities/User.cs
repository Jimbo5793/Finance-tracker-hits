namespace FinancialApp.DB.Entities;

public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string? Username { get; set; }
    public string? PasswordHash { get; set; }
    /// <summary>Currency code the totals and statistics are shown in. Null until the user chooses one.</summary>
    public string? PrimaryCurrency { get; set; }
    public DateTime CreatedAt { get; set; }
}