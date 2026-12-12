using FinancialApp.DB.Entities;

namespace FinancialApp.DAL.Repositories;

public interface IAuthTokenRepository
{
    Task AddAsync(AuthToken token, CancellationToken ct = default);
    Task<bool> IsActiveAsync(Guid jti, DateTime nowUtc, CancellationToken ct = default);

    /// <summary>
    /// When the token has not expired and was last used after <paramref name="idleSinceUtc"/>, marks it as used at
    /// <paramref name="nowUtc"/> (the idle time starts again) and returns true. Otherwise false. One atomic update.
    /// </summary>
    Task<bool> TouchIfActiveAsync(Guid jti, DateTime nowUtc, DateTime idleSinceUtc, CancellationToken ct = default);

    Task DeleteAsync(Guid jti, CancellationToken ct = default);
}