using FinancialApp.DB.Entities;

namespace FinancialApp.DAL.Repositories;

public interface IPendingSignupRepository
{
    /// <summary>Saves the sign-up, replacing an older pending sign-up for the same email.</summary>
    Task SaveAsync(PendingSignup signup, CancellationToken ct = default);

    Task<PendingSignup?> FindByEmailAsync(string email, CancellationToken ct = default);

    /// <summary>Counts one more wrong code and returns the new count, in one statement (safe for parallel tries).</summary>
    Task<int> AddFailedAttemptAsync(int id, CancellationToken ct = default);

    Task DeleteAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// Creates the user from the sign-up, writes the audit log entry and deletes the pending sign-up,
    /// in one transaction. Throws <see cref="UserTakenException"/> when the email or username was taken meanwhile.
    /// </summary>
    Task<User> CompleteAsync(PendingSignup signup, CancellationToken ct = default);
}
