using FinancialApp.BLL.Models;

namespace FinancialApp.BLL.Services;

public interface IUserSettingsService
{
    Task<PrimaryCurrencyDto> GetPrimaryCurrencyAsync(int userId, CancellationToken ct = default);

    /// <summary>Saves a code from the currency list. An empty or unknown code is an error on "primaryCurrency" and changes nothing.</summary>
    Task<ServiceResult<PrimaryCurrencyDto>> SetPrimaryCurrencyAsync(int userId, string? currency, CancellationToken ct = default);
    Task<UserProfileDto?> GetProfileAsync(int userId, CancellationToken ct = default);
}
