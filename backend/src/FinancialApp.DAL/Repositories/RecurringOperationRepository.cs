using System.Text.Json;
using FinancialApp.DB;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.DAL.Repositories;

public class RecurringOperationRepository(AppDbContext db) : IRecurringOperationRepository
{
    public async Task CreateWithAuditAsync(RecurringOperation recurring, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        db.RecurringOperations.Add(recurring);
        await db.SaveChangesAsync(ct);

        db.AuditLog.Add(new AuditLogEntry
        {
            UserId = recurring.UserId,
            Action = AuditActions.RecurringCreated,
            EntityType = "recurring_operation",
            EntityId = recurring.Id,
            Data = JsonSerializer.Serialize(AuditValues(recurring), JsonSerializerOptions.Web),
        });
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<RecurringOperation>> ListForUserAsync(int userId, CancellationToken ct = default) =>
        await db.RecurringOperations.AsNoTracking()
            .Where(r => r.UserId == userId)
            .OrderBy(r => r.Id)
            .ToListAsync(ct);

    public async Task<RecurringOperation?> SetActiveWithAuditAsync(
        int id, int userId, bool active, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var row = await db.RecurringOperations.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, ct);
        if (row is null)
            return null;

        var was = row.IsActive;
        row.IsActive = active;

        db.AuditLog.Add(new AuditLogEntry
        {
            UserId = userId,
            Action = AuditActions.RecurringActiveChanged,
            EntityType = "recurring_operation",
            EntityId = id,
            Data = JsonSerializer.Serialize(new { Was = was, Now = active }, JsonSerializerOptions.Web),
        });
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
        return row;
    }

    public async Task<bool> DeleteWithAuditAsync(int id, int userId, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var row = await db.RecurringOperations.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, ct);
        if (row is null)
            return false;

        var deleted = await db.RecurringOperations.Where(r => r.Id == id).ExecuteDeleteAsync(ct);
        if (deleted == 0)
            return false;

        db.AuditLog.Add(new AuditLogEntry
        {
            UserId = userId,
            Action = AuditActions.RecurringDeleted,
            EntityType = "recurring_operation",
            EntityId = id,
            Data = JsonSerializer.Serialize(AuditValues(row), JsonSerializerOptions.Web),
        });
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
        return true;
    }

    private static object AuditValues(RecurringOperation r) => new
    {
        r.WalletId,
        r.Type,
        r.Title,
        r.Amount,
        r.CategoryId,
        r.SubcategoryId,
        r.IsMandatory,
        r.Comment,
        r.DayOfMonth,
        r.StartsOn,
        r.EndsOn,
        r.MaxRuns,
        r.CountInPlan,
        r.IsActive,
    };
}