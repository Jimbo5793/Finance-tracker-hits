using FinancialApp.DB.Entities;

namespace FinancialApp.DAL.Repositories;

public interface IUserRepository
{
    Task<User?> FindByLoginAsync(string login, CancellationToken ct = default);
    Task<bool> EmailExistsAsync(string email, CancellationToken ct = default);
    Task<bool> UsernameExistsAsync(string username, CancellationToken ct = default);
}