using System.Text.Json;
using FinancialApp.DB;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinancialApp.DAL.Repositories;

public class WalletRepository(AppDbContext db) : IWalletRepository
{
    public async Task<IReadOnlyList<Wallet>> GetByUserAsync(int userId, CancellationToken ct = default) =>
        await db.Wallets.AsNoTracking()
            .Where(w => w.UserId == userId)
            .OrderBy(w => w.CreatedAt)
            .ThenBy(w => w.Id) // wallets created in the same transaction share created_at
            .ToListAsync(ct);

    public async Task<IReadOnlySet<string>> GetNamesAsync(int userId, CancellationToken ct = default)
    {
        var names = await db.Wallets.AsNoTracking()
            .Where(w => w.UserId == userId)
            .Select(w => w.Name)
            .ToListAsync(ct);
        return new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
    }

    public Task<bool> ExistsForUserAsync(int walletId, int userId, CancellationToken ct = default) =>
        db.Wallets.AnyAsync(w => w.Id == walletId && w.UserId == userId, ct);

    public Task<Wallet?> GetForUserAsync(int walletId, int userId, CancellationToken ct = default) =>
        db.Wallets.AsNoTracking().FirstOrDefaultAsync(w => w.Id == walletId && w.UserId == userId, ct);

    public Task<int> CountOperationsAsync(int walletId, CancellationToken ct = default) =>
        db.Operations.CountAsync(o => o.WalletId == walletId || o.ToWalletId == walletId, ct);

    public async Task UpdateWithAuditAsync(
        Wallet old, string name, string currency, decimal startingBalance, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var row = await db.Wallets.SingleAsync(w => w.Id == old.Id, ct);
        row.Name = name;
        row.CurrencyCode = currency;
        row.StartingBalance = startingBalance;

        db.AuditLog.Add(new AuditLogEntry
        {
            UserId = old.UserId,
            Action = AuditActions.WalletUpdated,
            EntityType = "wallet",
            EntityId = old.Id,
            Data = JsonSerializer.Serialize(new
            {
                Old = new { old.Name, Currency = old.CurrencyCode, old.StartingBalance },
                New = new { Name = name, Currency = currency, StartingBalance = startingBalance },
            }, JsonSerializerOptions.Web),
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
                                          {
                                              SqlState: PostgresErrorCodes.UniqueViolation,
                                              ConstraintName: "ux_wallets_user_name"
                                          })
        {
            throw new WalletNameTakenException(name, e);
        }

        await tx.CommitAsync(ct);
    }

    public async Task<bool> DeleteWithAuditAsync(Wallet wallet, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Locks the wallet row, so an operation cannot be added to it between the check and the delete.
        var locked = await db.Wallets.FromSqlInterpolated($"SELECT * FROM wallets WHERE id = {wallet.Id} FOR UPDATE")
            .AsNoTracking().AnyAsync(ct);
        if (!locked || await CountOperationsAsync(wallet.Id, ct) > 0)
            return false;

        await db.Wallets.Where(w => w.Id == wallet.Id).ExecuteDeleteAsync(ct);
        db.AuditLog.Add(new AuditLogEntry
        {
            UserId = wallet.UserId,
            Action = AuditActions.WalletDeleted,
            EntityType = "wallet",
            EntityId = wallet.Id,
            Data = JsonSerializer.Serialize(new
            {
                wallet.Name,
                wallet.Type,
                Currency = wallet.CurrencyCode,
                wallet.StartingBalance,
            }, JsonSerializerOptions.Web),
        });
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
        return true;
    }

    public async Task CreateWithAuditAsync(Wallet wallet, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        db.Wallets.Add(wallet);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
                                          {
                                              SqlState: PostgresErrorCodes.UniqueViolation,
                                              ConstraintName: "ux_wallets_user_name"
                                          })
        {
            throw new WalletNameTakenException(wallet.Name, e);
        }

        db.AuditLog.Add(new AuditLogEntry
        {
            UserId = wallet.UserId,
            Action = AuditActions.WalletCreated,
            EntityType = "wallet",
            EntityId = wallet.Id,
            Data = JsonSerializer.Serialize(new
            {
                wallet.Name,
                wallet.Type,
                Currency = wallet.CurrencyCode,
                wallet.StartingBalance,
            }, JsonSerializerOptions.Web),
        });
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
    }
}
