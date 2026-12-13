using System.Text.Json;
using FinancialApp.DB;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinancialApp.DAL.Repositories;

public class PlanRepository(AppDbContext db) : IPlanRepository
{
    public Task<Plan?> GetAsync(int userId, DateOnly month, CancellationToken ct = default) =>
        db.Plans.AsNoTracking().Include(p => p.Items).FirstOrDefaultAsync(p => p.UserId == userId && p.Month == month, ct);

    public async Task<IReadOnlyList<Plan>> GetAllAsync(int userId, CancellationToken ct = default) =>
        await db.Plans.AsNoTracking().Include(p => p.Items)
            .Where(p => p.UserId == userId)
            .OrderByDescending(p => p.Month)
            .ToListAsync(ct);

    public async Task SaveAsync(int userId, DateOnly month, Action<Plan> change, object auditData,
        CancellationToken ct = default, string action = AuditActions.PlanUpdated)
    {
        try
        {
            await TrySaveAsync(userId, month, change, auditData, action, ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { ConstraintName: "ux_plans_user_month" })
        {
            // A parallel request created the plan between our read and our insert: change that one instead.
            db.ChangeTracker.Clear();
            await TrySaveAsync(userId, month, change, auditData, action, ct);
        }
    }

    private async Task TrySaveAsync(int userId, DateOnly month, Action<Plan> change, object auditData, string action, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var plan = await db.Plans.Include(p => p.Items).FirstOrDefaultAsync(p => p.UserId == userId && p.Month == month, ct);
        if (plan is null)
        {
            plan = new Plan { UserId = userId, Month = month };
            db.Plans.Add(plan);
        }

        change(plan);
        db.Entry(plan).State = plan.Id == 0 ? EntityState.Added : EntityState.Modified; // touches updated_at
        await db.SaveChangesAsync(ct);

        db.AuditLog.Add(new AuditLogEntry
        {
            UserId = userId,
            Action = action,
            EntityType = "plan",
            EntityId = plan.Id,
            Data = JsonSerializer.Serialize(auditData, JsonSerializerOptions.Web),
        });
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
    }
}