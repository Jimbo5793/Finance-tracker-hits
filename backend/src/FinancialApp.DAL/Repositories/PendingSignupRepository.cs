using System.Text.Json;
using FinancialApp.DB;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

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

    public Task<PendingSignup?> FindByEmailAsync(string email, CancellationToken ct = default) =>
        db.PendingSignups.AsNoTracking().FirstOrDefaultAsync(p => p.Email == email, ct);

    public async Task<int> AddFailedAttemptAsync(int id, CancellationToken ct = default)
    {
        // An UPDATE cannot be composed (no FirstOrDefault in SQL), so the one returned row is read as a list.
        var counts = await db.Database.SqlQuery<int>($"""
            UPDATE pending_signups
            SET failed_attempts = LEAST(failed_attempts + 1, {PendingSignup.MaxFailedAttempts})
            WHERE id = {id}
            RETURNING failed_attempts AS "Value"
            """).ToListAsync(ct);
        // No row: the sign-up was deleted meanwhile (e.g. by a parallel try), which counts as no tries left.
        return counts.Count > 0 ? counts[0] : PendingSignup.MaxFailedAttempts;
    }

    public Task DeleteAsync(int id, CancellationToken ct = default) =>
        db.PendingSignups.Where(p => p.Id == id).ExecuteDeleteAsync(ct);

    public async Task<User> CompleteAsync(PendingSignup signup, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var user = new User { Email = signup.Email, Username = signup.Username, PasswordHash = signup.PasswordHash };
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
                                          {
                                              SqlState: PostgresErrorCodes.UniqueViolation
                                          } pg)
        {
            db.Entry(user).State = EntityState.Detached;
            throw new UserTakenException(pg.ConstraintName == "ux_users_username" ? "username" : "email", e);
        }

        db.AuditLog.Add(new AuditLogEntry
        {
            UserId = user.Id,
            Action = AuditActions.UserCreated,
            EntityType = "user",
            EntityId = user.Id,
            Data = JsonSerializer.Serialize(new { user.Email, user.Username }, JsonSerializerOptions.Web),
        });
        await db.SaveChangesAsync(ct);
        await db.PendingSignups.Where(p => p.Id == signup.Id).ExecuteDeleteAsync(ct);

        await tx.CommitAsync(ct);
        return user;
    }
}
