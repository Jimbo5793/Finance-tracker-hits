namespace FinancialApp.BLL.Models;

/// <summary>
/// Settings for the exchange rate API (https://www.exchangerate-api.com), section "RateProvider".
/// The key is never written in appsettings or code: set RateProvider__ApiKey (Docker: RATE_PROVIDER_API_KEY
/// in .env) or use dotnet user-secrets.
/// </summary>
public class RateProviderOptions
{
    public const string Section = "RateProvider";

    public string BaseUrl { get; set; } = "https://v6.exchangerate-api.com/v6/";
    public string ApiKey { get; set; } = "";
    public string BaseCurrency { get; set; } = "USD";
    public int TimeoutSeconds { get; set; } = 10;
}
