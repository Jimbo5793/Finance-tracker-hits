using System.Text.Json;
using FinancialApp.DB;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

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

    public async Task<IReadOnlyList<int>> GetDueIdsAsync(DateOnly dueThrough, CancellationToken ct = default) =>
        await db.RecurringOperations.AsNoTracking()
            .Where(r => r.IsActive && r.StartsOn <= dueThrough && (r.LastRunOn == null || r.LastRunOn < dueThrough))
            .OrderBy(r => r.Id)
            .Select(r => r.Id)
            .ToListAsync(ct);

    public Task<RecurringOperation?> GetAsync(int id, CancellationToken ct = default) =>
        db.RecurringOperations.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<RecordRunResult> RecordRunAsync(int id, DateOnly runDate, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var row = await db.RecurringOperations
                .FromSqlInterpolated($"SELECT * FROM recurring_operations WHERE id = {id} FOR UPDATE")
                .AsNoTracking().FirstOrDefaultAsync(ct);

            if (row is null || !row.IsActive
                || (row.MaxRuns is { } maxRuns && row.RunsDone >= maxRuns)
                || (row.EndsOn is { } endsOn && runDate > endsOn))
                return new RecordRunResult(RecordRunOutcome.Stopped);

            if (row.LastRunOn is { } last && last >= runDate)
                return new RecordRunResult(RecordRunOutcome.AlreadyDone);

            var operation = new Operation
            {
                WalletId = row.WalletId,
                Type = row.Type,
                Title = row.Title,
                Amount = row.Amount,
                OccurredAt = runDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                CategoryId = row.CategoryId,
                SubcategoryId = row.SubcategoryId,
                IsMandatory = row.IsMandatory,
                Comment = row.Comment,
                RecurringOperationId = row.Id,
                ScheduledFor = runDate,
            };
            db.Operations.Add(operation);
            await db.SaveChangesAsync(ct);

            await db.RecurringOperations.Where(r => r.Id == id).ExecuteUpdateAsync(s => s
                .SetProperty(r => r.LastRunOn, (DateOnly?)runDate)
                .SetProperty(r => r.RunsDone, r => r.RunsDone + 1), ct);

            db.AuditLog.Add(new AuditLogEntry
            {
                UserId = row.UserId,
                Action = AuditActions.OperationCreated,
                EntityType = "operation",
                EntityId = operation.Id,
                Data = JsonSerializer.Serialize(new
                {
                    operation.WalletId,
                    operation.Type,
                    operation.Title,
                    operation.Amount,
                    Date = runDate,
                    RecurringOperationId = id,
                    Source = "schedule",
                }, JsonSerializerOptions.Web),
            });
            await db.SaveChangesAsync(ct);

            await tx.CommitAsync(ct);
            db.ChangeTracker.Clear();
            return new RecordRunResult(RecordRunOutcome.Recorded, operation.Id);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { ConstraintName: "ux_operations_recurring_date" })
        {
            db.ChangeTracker.Clear();
            await tx.RollbackAsync(ct);
            await MarkMissedAsync(id, runDate, ct);
            return new RecordRunResult(RecordRunOutcome.AlreadyDone);
        }
        catch
        {
            db.ChangeTracker.Clear();
            throw;
        }
    }
    public Task MarkMissedAsync(int id, DateOnly runDate, CancellationToken ct = default) =>
        db.RecurringOperations
            .Where(r => r.Id == id && (r.LastRunOn == null || r.LastRunOn < runDate))
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.LastRunOn, (DateOnly?)runDate), ct);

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