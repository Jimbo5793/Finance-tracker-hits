namespace FinancialApp.BLL.Models;

/// <summary>Mail server settings, section "Smtp". Locally (Docker) this is Mailpit, which keeps every mail.</summary>
public class SmtpOptions
{
    public const string Section = "Smtp";

    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1025;
    public bool EnableSsl { get; set; }
    /// <summary>Empty: no login (Mailpit does not need one).</summary>
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string From { get; set; } = "no-reply@finance-tracker.local";
    public int TimeoutSeconds { get; set; } = 10;
}
