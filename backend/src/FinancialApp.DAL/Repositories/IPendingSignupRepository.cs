using FinancialApp.DB.Entities;

namespace FinancialApp.DAL.Repositories;

public interface IPendingSignupRepository
{
    /// <summary>Saves the sign-up, replacing an older pending sign-up for the same email.</summary>
    Task SaveAsync(PendingSignup signup, CancellationToken ct = default);
}
