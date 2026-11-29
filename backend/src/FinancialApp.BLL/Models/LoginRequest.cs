namespace FinancialApp.BLL.Models;

public record LoginRequest(string? Username, string? Password)
{
    /// <summary>Without the password: ASP.NET writes action arguments to the trace log.</summary>
    public override string ToString() => $"LoginRequest {{ Username = {Username}, Password = *** }}";
}