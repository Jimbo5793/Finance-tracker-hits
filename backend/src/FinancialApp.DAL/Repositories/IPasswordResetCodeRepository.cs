using FinancialApp.DB.Entities;

namespace FinancialApp.DAL.Repositories;

public interface IPasswordResetCodeRepository
{
    Task SaveAsync(PasswordResetCode code, CancellationToken ct = default);
}