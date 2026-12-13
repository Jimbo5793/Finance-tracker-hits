using FinancialApp.BLL.Models;

namespace FinancialApp.BLL.Services;

public interface IPasswordResetService
{
    Task<PasswordResetResult> RequestAsync(PasswordResetRequest request, CancellationToken ct = default);
}