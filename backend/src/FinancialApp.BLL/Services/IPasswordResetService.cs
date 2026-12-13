using FinancialApp.BLL.Models;

namespace FinancialApp.BLL.Services;

public interface IPasswordResetService
{
    Task<PasswordResetResult> RequestAsync(PasswordResetRequest request, CancellationToken ct = default);
    Task<ConfirmPasswordResetResult> ConfirmAsync(ConfirmPasswordResetRequest request, CancellationToken ct = default);
}