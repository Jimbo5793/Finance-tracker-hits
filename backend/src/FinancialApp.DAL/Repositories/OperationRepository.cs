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
            Data = JsonSerializer.Serialize(AuditValues(operation), JsonSerializerOptions.Web),
        });
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
    }

    public Task<Operation?> GetForUserAsync(int id, int userId, CancellationToken ct = default) =>
        db.Operations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id && o.Wallet!.UserId == userId, ct);

    public async Task UpdateWithAuditAsync(Operation old, Operation changed, int userId, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var row = await db.Operations.SingleAsync(o => o.Id == changed.Id, ct);
        row.WalletId = changed.WalletId;
        row.Type = changed.Type;
        row.Title = changed.Title;
        row.Amount = changed.Amount;
        row.OccurredAt = changed.OccurredAt;
        row.CategoryId = changed.CategoryId;
        row.SubcategoryId = changed.SubcategoryId;
        row.IsMandatory = changed.IsMandatory;
        row.Comment = changed.Comment;
        row.TaxAmount = changed.TaxAmount;

        db.AuditLog.Add(new AuditLogEntry
        {
            UserId = userId,
            Action = AuditActions.OperationUpdated,
            EntityType = "operation",
            EntityId = row.Id,
            Data = JsonSerializer.Serialize(new { Old = AuditValues(old), New = AuditValues(row) }, JsonSerializerOptions.Web),
        });
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
    }

    public async Task<bool> DeleteWithAuditAsync(Operation operation, int userId, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        if (await db.Operations.Where(o => o.Id == operation.Id).ExecuteDeleteAsync(ct) == 0)
            return false;

        db.AuditLog.Add(new AuditLogEntry
        {
            UserId = userId,
            Action = AuditActions.OperationDeleted,
            EntityType = "operation",
            EntityId = operation.Id,
            Data = JsonSerializer.Serialize(AuditValues(operation), JsonSerializerOptions.Web),
        });
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
        return true;
    }

    private static object AuditValues(Operation operation) => new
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
    };

    public async Task<IReadOnlyList<Operation>> GetForUserAsync(
        int userId, int? walletId, string? type, int limit, int offset, CancellationToken ct = default)
    {
        var query = db.Operations.AsNoTracking().Where(o => o.Wallet!.UserId == userId);

        if (walletId is not null)
            query = query.Where(o => o.WalletId == walletId.Value || o.ToWalletId == walletId.Value);
        if (type is not null) query = query.Where(o => o.Type == type);

        return await query
            .OrderByDescending(o => o.OccurredAt)
            .ThenByDescending(o => o.Id)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<MonthOperation>> GetIncomesAndExpensesAsync(
        int userId, DateOnly start, DateOnly end, CancellationToken ct = default)
    {
        var from = start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var to = end.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        var rows = await db.Operations.AsNoTracking()
            .Where(o => o.Wallet!.UserId == userId && o.Type != OperationTypes.Transfer
                        && o.OccurredAt >= from && o.OccurredAt < to)
            .Select(o => new
            {
                o.Id, o.Type, o.Amount, o.Wallet!.CurrencyCode, o.OccurredAt,
                o.CategoryId, CategoryName = o.Category!.Name, CategoryIcon = o.Category.Icon,
                o.SubcategoryId, SubcategoryName = o.Subcategory!.Name,
            })
            .ToListAsync(ct);

        return rows.Select(r => new MonthOperation(r.Id, r.Type, r.Amount, r.CurrencyCode, DateOnly.FromDateTime(r.OccurredAt),
            r.CategoryId, r.CategoryName, r.CategoryIcon, r.SubcategoryId, r.SubcategoryName)).ToList();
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