using FinancialApp.DB.Entities;

namespace FinancialApp.DAL.Repositories;

public interface IPasswordResetCodeRepository
{
    Task SaveAsync(PasswordResetCode code, CancellationToken ct = default);
    Task<PasswordResetCode?> FindByEmailAsync(string email, CancellationToken ct = default);
    Task<int> AddFailedAttemptAsync(int id, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
    Task<bool> CompleteAsync(PasswordResetCode code, string passwordHash, DateTime now, CancellationToken ct = default);
}