using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinancialApp.DB.Configs;

public class RecurringOperationConfig : IEntityTypeConfiguration<RecurringOperation>
{
    public void Configure(EntityTypeBuilder<RecurringOperation> b)
    {
        var types = string.Join(", ", OperationTypes.Creatable.Select(t => $"'{t}'"));

        b.ToTable("recurring_operations", t =>
        {
            t.HasCheckConstraint("ck_recurring_operations_id_range",
                $"id BETWEEN {IdRanges.RecurringOperationsStart} AND {IdRanges.RecurringOperationsEnd}");
            t.HasCheckConstraint("ck_recurring_operations_type", $"type IN ({types})");
            t.HasCheckConstraint("ck_recurring_operations_amount", "amount > 0");
            t.HasCheckConstraint("ck_recurring_operations_day", "day_of_month BETWEEN 1 AND 31");
            t.HasCheckConstraint("ck_recurring_operations_title_length",
                $"char_length(title) BETWEEN 1 AND {Operation.MaxTitleLength}");
            t.HasCheckConstraint("ck_recurring_operations_comment_length",
                $"char_length(comment) <= {Operation.MaxCommentLength}");
            t.HasCheckConstraint("ck_recurring_operations_subcategory_has_category",
                "subcategory_id IS NULL OR category_id IS NOT NULL");
            t.HasCheckConstraint("ck_recurring_operations_mandatory",
                $"(type = '{OperationTypes.Expense}' AND is_mandatory IS NOT NULL) OR " +
                $"(type <> '{OperationTypes.Expense}' AND is_mandatory IS NULL)");
            t.HasCheckConstraint("ck_recurring_operations_one_end", "ends_on IS NULL OR max_runs IS NULL");
            t.HasCheckConstraint("ck_recurring_operations_end_after_start", "ends_on IS NULL OR ends_on >= starts_on");
            t.HasCheckConstraint("ck_recurring_operations_max_runs", "max_runs IS NULL OR max_runs > 0");
            t.HasCheckConstraint("ck_recurring_operations_runs_done", "runs_done >= 0");
        });

        b.HasKey(r => r.Id);
        b.Property(r => r.Id).HasColumnName("id").UseSequence("recurring_operations_id_seq");
        b.Property(r => r.UserId).HasColumnName("user_id");
        b.Property(r => r.WalletId).HasColumnName("wallet_id");
        b.Property(r => r.Type).HasColumnName("type").HasMaxLength(10).IsRequired();
        b.Property(r => r.Title).HasColumnName("title").HasMaxLength(Operation.MaxTitleLength).IsRequired();
        b.Property(r => r.Amount).HasColumnName("amount").HasColumnType("numeric(18,2)");
        b.Property(r => r.CategoryId).HasColumnName("category_id");
        b.Property(r => r.SubcategoryId).HasColumnName("subcategory_id");
        b.Property(r => r.IsMandatory).HasColumnName("is_mandatory");
        b.Property(r => r.Comment).HasColumnName("comment").HasMaxLength(Operation.MaxCommentLength);
        b.Property(r => r.DayOfMonth).HasColumnName("day_of_month");
        b.Property(r => r.StartsOn).HasColumnName("starts_on").HasColumnType("date");
        b.Property(r => r.EndsOn).HasColumnName("ends_on").HasColumnType("date");
        b.Property(r => r.MaxRuns).HasColumnName("max_runs");
        b.Property(r => r.CountInPlan).HasColumnName("count_in_plan").HasDefaultValue(true);
        b.Property(r => r.IsActive).HasColumnName("is_active").HasDefaultValue(true);
        b.Property(r => r.LastRunOn).HasColumnName("last_run_on").HasColumnType("date");
        b.Property(r => r.RunsDone).HasColumnName("runs_done").HasDefaultValue(0);
        b.Property(r => r.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").HasDefaultValueSql("now()");
        b.Property(r => r.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").HasDefaultValueSql("now()");

        b.HasOne(r => r.User).WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(r => r.Wallet).WithMany().HasForeignKey(r => r.WalletId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(r => r.Category).WithMany().HasForeignKey(r => r.CategoryId).OnDelete(DeleteBehavior.SetNull);

        b.HasOne(r => r.Subcategory).WithMany()
            .HasForeignKey(r => new { r.SubcategoryId, r.CategoryId })
            .HasPrincipalKey(s => new { s.Id, s.ParentId })
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(r => new { r.UserId, r.IsActive }).HasDatabaseName("ix_recurring_operations_user_active");
        b.HasIndex(r => r.WalletId).HasDatabaseName("ix_recurring_operations_wallet");
    }
}