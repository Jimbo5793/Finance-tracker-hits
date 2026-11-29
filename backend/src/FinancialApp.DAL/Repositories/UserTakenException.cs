namespace FinancialApp.DAL.Repositories;

/// <summary>Another user got the email or username first (caught by the database's unique index).</summary>
public class UserTakenException(string field, Exception inner)
    : Exception($"A user with this {field} already exists.", inner)
{
    /// <summary>"email" or "username".</summary>
    public string Field { get; } = field;
}
