using FinancialApp.DB.Configs;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.DB;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Currency> Currencies => Set<Currency>();
    public DbSet<Wallet> Wallets => Set<Wallet>();
    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Subcategory> Subcategories => Set<Subcategory>();
    public DbSet<Operation> Operations => Set<Operation>();
    public DbSet<AuthToken> AuthTokens => Set<AuthToken>();
    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();
    public DbSet<RateJobRun> RateJobRuns => Set<RateJobRun>();
    public DbSet<PendingSignup> PendingSignups => Set<PendingSignup>();
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<PlanItem> PlanItems => Set<PlanItem>();
    public DbSet<PasswordResetCode> PasswordResetCodes => Set<PasswordResetCode>();
    public DbSet<RecurringOperation> RecurringOperations => Set<RecurringOperation>();
    public DbSet<RecurringRunIssue> RecurringRunIssues => Set<RecurringRunIssue>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("citext");
        modelBuilder.HasSequence<int>("users_id_seq").StartsAt(IdRanges.UsersStart).HasMax(IdRanges.UsersEnd);
        modelBuilder.HasSequence<int>("wallets_id_seq").StartsAt(IdRanges.WalletsStart).HasMax(IdRanges.WalletsEnd);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        modelBuilder.HasSequence<int>("categories_id_seq").StartsAt(IdRanges.CategoriesStart).HasMax(IdRanges.CategoriesEnd);
        modelBuilder.HasSequence<int>("subcategories_id_seq").StartsAt(IdRanges.SubcategoriesStart).HasMax(IdRanges.SubcategoriesEnd);
        modelBuilder.HasSequence<int>("operations_id_seq").StartsAt(IdRanges.OperationsStart).HasMax(IdRanges.OperationsEnd);
        modelBuilder.HasSequence<int>("auth_tokens_id_seq").StartsAt(IdRanges.AuthTokensStart).HasMax(IdRanges.AuthTokensEnd);
        modelBuilder.HasSequence<int>("exchange_rates_id_seq").StartsAt(IdRanges.ExchangeRatesStart).HasMax(IdRanges.ExchangeRatesEnd);
        modelBuilder.HasSequence<int>("rate_job_runs_id_seq").StartsAt(IdRanges.RateJobRunsStart).HasMax(IdRanges.RateJobRunsEnd);
        modelBuilder.HasSequence<int>("pending_signups_id_seq").StartsAt(IdRanges.PendingSignupsStart).HasMax(IdRanges.PendingSignupsEnd);
        modelBuilder.HasSequence<int>("plans_id_seq").StartsAt(IdRanges.PlansStart).HasMax(IdRanges.PlansEnd);
        modelBuilder.HasSequence<int>("plan_items_id_seq").StartsAt(IdRanges.PlanItemsStart).HasMax(IdRanges.PlanItemsEnd);
        modelBuilder.HasSequence<int>("password_reset_codes_id_seq").StartsAt(IdRanges.PasswordResetCodesStart).HasMax(IdRanges.PasswordResetCodesEnd);
        modelBuilder.HasSequence<int>("recurring_operations_id_seq").StartsAt(IdRanges.RecurringOperationsStart).HasMax(IdRanges.RecurringOperationsEnd);
        modelBuilder.HasSequence<int>("recurring_run_issues_id_seq").StartsAt(IdRanges.RecurringRunIssuesStart).HasMax(IdRanges.RecurringRunIssuesEnd);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        TouchUpdatedAt();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        TouchUpdatedAt();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    private void TouchUpdatedAt()
    {
        foreach (var e in ChangeTracker.Entries<Wallet>().Where(e => e.State == EntityState.Modified))
            e.Entity.UpdatedAt = DateTime.UtcNow;
        foreach (var e in ChangeTracker.Entries<Plan>().Where(e => e.State == EntityState.Modified))
            e.Entity.UpdatedAt = DateTime.UtcNow;
        foreach (var e in ChangeTracker.Entries<RecurringOperation>().Where(e => e.State == EntityState.Modified))
            e.Entity.UpdatedAt = DateTime.UtcNow;
    }
}