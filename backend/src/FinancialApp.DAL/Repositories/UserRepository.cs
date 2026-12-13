using System.Text.Json;
using FinancialApp.DB;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.DAL.Repositories;

public class UserRepository(AppDbContext db) : IUserRepository
{
    public async Task<User?> FindByLoginAsync(string login, CancellationToken ct = default) =>
        login.Contains('@')
            ? await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == login, ct)
            : await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Username == login, ct);
    public async Task<User?> FindByIdAsync(int id, CancellationToken ct = default) =>
        await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, ct);
        
    public Task<bool> EmailExistsAsync(string email, CancellationToken ct = default) =>
        db.Users.AnyAsync(u => u.Email == email, ct);

    public Task<bool> UsernameExistsAsync(string username, CancellationToken ct = default) =>
        db.Users.AnyAsync(u => u.Username == username, ct);

    public Task<string?> GetPrimaryCurrencyAsync(int userId, CancellationToken ct = default) =>
        db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.PrimaryCurrency).FirstOrDefaultAsync(ct);

    public async Task SetPrimaryCurrencyWithAuditAsync(int userId, string currency, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var user = await db.Users.SingleAsync(u => u.Id == userId, ct);
        var old = user.PrimaryCurrency;
        user.PrimaryCurrency = currency;

        db.AuditLog.Add(new AuditLogEntry
        {
            UserId = userId,
            Action = AuditActions.PrimaryCurrencyChanged,
            EntityType = "user",
            EntityId = userId,
            Data = JsonSerializer.Serialize(new { Old = old, New = currency }, JsonSerializerOptions.Web),
        });
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
    }
}
