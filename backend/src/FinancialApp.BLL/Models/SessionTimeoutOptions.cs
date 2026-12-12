namespace FinancialApp.BLL.Models;

public class SessionTimeoutOptions
{
    public const string Section = "Session";

    /// <summary>A session ends after this many minutes without a call; every call starts the time again.</summary>
    public int IdleTimeoutMinutes { get; set; } = 30;
}
