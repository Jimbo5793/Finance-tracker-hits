using FinancialApp.DB;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.DAL.Repositories;

public class PasswordResetCodeRepository(AppDbContext db) : IPasswordResetCodeRepository
{
    public async Task SaveAsync(PasswordResetCode code, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        await db.PasswordResetCodes.Where(p => p.Email == code.Email).ExecuteDeleteAsync(ct);
        db.PasswordResetCodes.Add(code);
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
    }
}