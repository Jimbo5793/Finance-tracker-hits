using System.Text.Json;
using FinancialApp.DB;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.DAL.Repositories;

public class OperationRepository(AppDbContext db) : IOperationRepository
{
    public async Task<IReadOnlyDictionary<int, decimal>> GetNetByWalletAsync(
        IReadOnlyCollection<int> walletIds, CancellationToken ct = default)
    {
        var ids = walletIds.ToArray();

        var own = await db.Operations.AsNoTracking()
            .Where(o => ids.Contains(o.WalletId))
            .GroupBy(o => o.WalletId)
            .Select(g => new
            {
                WalletId = g.Key,
                Net = g.Sum(o => o.Type == OperationTypes.Income ? o.Amount : -o.Amount)
            })
            .ToListAsync(ct);

        var incoming = await db.Operations.AsNoTracking()
            .Where(o => o.ToWalletId != null && ids.Contains(o.ToWalletId.Value))
            .GroupBy(o => o.ToWalletId!.Value)
            .Select(g => new
            {
                WalletId = g.Key,
                Received = g.Sum(o => o.ToAmount ?? o.Amount)
            })
            .ToListAsync(ct);

        var net = own.ToDictionary(r => r.WalletId, r => r.Net);
        foreach (var r in incoming)
            net[r.WalletId] = net.GetValueOrDefault(r.WalletId) + r.Received;

        return net;
    }

    public async Task CreateWithAuditAsync(Operation operation, int userId, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        db.Operations.Add(operation);
        await db.SaveChangesAsync(ct);

        db.AuditLog.Add(new AuditLogEntry
        {
            UserId = userId,
            Action = AuditActions.OperationCreated,
            EntityType = "operation",
            EntityId = operation.Id,
            Data = JsonSerializer.Serialize(new
            {
                operation.WalletId,
                operation.ToWalletId,
                operation.Type,
                operation.Title,
                operation.Amount,
                operation.ToAmount,
                ExchangeRate = operation.ConversionRate,
                operation.RateDate,
                Date = DateOnly.FromDateTime(operation.OccurredAt),
                operation.CategoryId,
                operation.SubcategoryId,
                Mandatory = operation.IsMandatory,
                operation.Comment,
                operation.TaxAmount,
            }, JsonSerializerOptions.Web),
        });
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<Operation>> GetForUserAsync(
        int userId, int? walletId, string? type, int limit, int offset, CancellationToken ct = default)
    {
        var query = db.Operations.AsNoTracking().Where(o => o.Wallet!.UserId == userId);

        if (walletId is not null) query = query.Where(o => o.WalletId == walletId.Value);
        if (type is not null) query = query.Where(o => o.Type == type);

        return await query
            .OrderByDescending(o => o.OccurredAt)
            .ThenByDescending(o => o.Id)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyDictionary<int, string>> GetWalletCurrenciesAsync(
        int userId, IReadOnlyCollection<int> walletIds, CancellationToken ct = default)
    {
        var ids = walletIds.ToArray();
        return await db.Wallets.AsNoTracking()
            .Where(w => w.UserId == userId && ids.Contains(w.Id))
            .ToDictionaryAsync(w => w.Id, w => w.CurrencyCode, ct);
    }
}