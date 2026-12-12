namespace FinancialApp.API.Auth;

public class JwtOptions
{
    public const string Section = "Jwt";

    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";
    /// <summary>
    /// The longest a token can live, however active the session is. The session itself ends earlier after
    /// Session:IdleTimeoutMinutes without calls, so this must be well above that.
    /// </summary>
    public int LifetimeMinutes { get; set; } = 720;
}