using FinancialApp.BLL.Models;
using FinancialApp.DAL.Repositories;

namespace FinancialApp.BLL.Services;

public class UserSettingsService(IUserRepository users, ICurrencyRepository currencies) : IUserSettingsService
{
    public const string Field = "primaryCurrency";
    public const string NoPrimaryCurrencyMessage = "Choose a primary currency first (PUT /users/me/primary-currency).";

    public async Task<PrimaryCurrencyDto> GetPrimaryCurrencyAsync(int userId, CancellationToken ct = default) =>
        new(await users.GetPrimaryCurrencyAsync(userId, ct));

    public async Task<ServiceResult<PrimaryCurrencyDto>> SetPrimaryCurrencyAsync(
        int userId, string? currency, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(currency))
            return ServiceResult<PrimaryCurrencyDto>.Invalid(Field, "Primary currency is required.");

        var all = (await currencies.GetAllAsync(ct)).Select(c => c.Code).ToList();
        var code = all.FirstOrDefault(c => string.Equals(c, currency.Trim(), StringComparison.OrdinalIgnoreCase));
        if (code is null)
            return ServiceResult<PrimaryCurrencyDto>.Invalid(Field,
                $"\"{currency}\" is not in the currency list. Allowed: {string.Join(", ", all)}.");

        // Only the setting changes. Operations and wallets keep their own currencies and amounts.
        await users.SetPrimaryCurrencyWithAuditAsync(userId, code, ct);
        return ServiceResult<PrimaryCurrencyDto>.Ok(new PrimaryCurrencyDto(code));
    }
    public async Task<UserProfileDto?> GetProfileAsync(int userId, CancellationToken ct = default)
{
    var user = await users.FindByIdAsync(userId, ct);
    return user is null ? null : new UserProfileDto(user.Username, user.Email);
}
}
