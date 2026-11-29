using FinancialApp.DB;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.DAL.Repositories;

public class PendingSignupRepository(AppDbContext db) : IPendingSignupRepository
{
    public async Task SaveAsync(PendingSignup signup, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        await db.PendingSignups.Where(p => p.Email == signup.Email).ExecuteDeleteAsync(ct);
        db.PendingSignups.Add(signup);
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
    }
}
