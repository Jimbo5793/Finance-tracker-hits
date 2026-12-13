using FinancialApp.DB.Entities;

namespace FinancialApp.DAL.Repositories;

public interface IUserRepository
{
    Task<User?> FindByLoginAsync(string login, CancellationToken ct = default);
    Task<User?> FindByIdAsync(int id, CancellationToken ct = default);
    Task<bool> EmailExistsAsync(string email, CancellationToken ct = default);
    Task<bool> UsernameExistsAsync(string username, CancellationToken ct = default);

    /// <summary>The user's primary currency, or null if they have not chosen one.</summary>
    Task<string?> GetPrimaryCurrencyAsync(int userId, CancellationToken ct = default);

    /// <summary>Saves the primary currency and an audit log entry with the old and the new value, in one transaction.</summary>
    Task SetPrimaryCurrencyWithAuditAsync(int userId, string currency, CancellationToken ct = default);

}