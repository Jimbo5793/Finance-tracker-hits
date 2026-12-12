using FinancialApp.BLL.Models;

namespace FinancialApp.BLL.Services;

public interface IAuthService
{
    Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken ct = default);
    /// <summary>
    /// True when the token is logged in, not expired and was used within the idle timeout (Session:IdleTimeoutMinutes).
    /// Then the idle time starts again. Called for every request with a token.
    /// </summary>
    Task<bool> IsTokenActiveAsync(Guid jti, CancellationToken ct = default);

    Task LogoutAsync(Guid jti, CancellationToken ct = default);
}