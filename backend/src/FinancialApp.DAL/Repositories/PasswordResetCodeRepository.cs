using System.Text.Json;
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

    public Task<PasswordResetCode?> FindByEmailAsync(string email, CancellationToken ct = default) =>
        db.PasswordResetCodes.AsNoTracking().FirstOrDefaultAsync(p => p.Email == email, ct);

    public async Task<int> AddFailedAttemptAsync(int id, CancellationToken ct = default)
    {
        var counts = await db.Database.SqlQuery<int>($"""
            UPDATE password_reset_codes
            SET failed_attempts = LEAST(failed_attempts + 1, {PasswordResetCode.MaxFailedAttempts})
            WHERE id = {id}
            RETURNING failed_attempts AS "Value"
            """).ToListAsync(ct);
        return counts.Count > 0 ? counts[0] : PasswordResetCode.MaxFailedAttempts;
    }

    public Task DeleteAsync(int id, CancellationToken ct = default) =>
        db.PasswordResetCodes.Where(p => p.Id == id).ExecuteDeleteAsync(ct);

    public async Task<bool> CompleteAsync(
        PasswordResetCode code, string passwordHash, DateTime now, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var marked = await db.PasswordResetCodes
            .Where(p => p.Id == code.Id && p.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.UsedAt, now), ct);
        if (marked == 0)
            return false;

        var user = await db.Users.SingleAsync(u => u.Email == code.Email, ct);
        user.PasswordHash = passwordHash;
        await db.AuthTokens.Where(t => t.UserId == user.Id).ExecuteDeleteAsync(ct);

        db.AuditLog.Add(new AuditLogEntry
        {
            UserId = user.Id,
            Action = AuditActions.PasswordReset,
            EntityType = "user",
            EntityId = user.Id,
            Data = JsonSerializer.Serialize(new { Reason = "recovery code" }, JsonSerializerOptions.Web),
        });
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
        return true;
    }
}