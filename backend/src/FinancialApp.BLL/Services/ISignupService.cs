using FinancialApp.BLL.Models;
using FinancialApp.DB.Entities;

namespace FinancialApp.BLL.Services;

public interface ISignupService
{
    /// <summary>
    /// Sends a 6-digit code to the email and, only when the email was sent, saves a pending sign-up
    /// that expires after <see cref="SignupService.CodeLifetime"/>.
    /// </summary>
    Task<SignupResult> SignupAsync(SignupRequest request, CancellationToken ct = default);

    /// <summary>
    /// Checks the code of the email's pending sign-up. The right code creates the user and deletes the
    /// pending sign-up. A wrong code counts as a try; after <see cref="PendingSignup.MaxFailedAttempts"/>
    /// the pending sign-up is deleted. An expired one is deleted too.
    /// </summary>
    Task<VerifySignupResult> VerifyAsync(VerifySignupRequest request, CancellationToken ct = default);
}
