using FinancialApp.BLL.Models;

namespace FinancialApp.BLL.Services;

public interface ISignupService
{
    /// <summary>
    /// Sends a 6-digit code to the email and, only when the email was sent, saves a pending sign-up
    /// that expires after <see cref="SignupService.CodeLifetime"/>.
    /// </summary>
    Task<SignupResult> SignupAsync(SignupRequest request, CancellationToken ct = default);
}
