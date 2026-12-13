using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinancialApp.DB.Configs;

public class OperationConfig : IEntityTypeConfiguration<Operation>
{
    public void Configure(EntityTypeBuilder<Operation> b)
    {
        var types = string.Join(", ", OperationTypes.Stored.Select(t => $"'{t}'"));

        b.ToTable("operations", t =>
        {
            t.HasCheckConstraint("ck_operations_id_range",
                $"id BETWEEN {IdRanges.OperationsStart} AND {IdRanges.OperationsEnd}");
            t.HasCheckConstraint("ck_operations_type", $"type IN ({types})");
            t.HasCheckConstraint("ck_operations_amount", "amount > 0");
            t.HasCheckConstraint("ck_operations_tax_amount", "tax_amount IS NULL OR (tax_amount >= 0 AND tax_amount <= amount)");
            t.HasCheckConstraint("ck_operations_comment_length", $"char_length(comment) <= {Operation.MaxCommentLength}");
            t.HasCheckConstraint("ck_operations_subcategory_has_category", "subcategory_id IS NULL OR category_id IS NOT NULL");
            t.HasCheckConstraint("ck_operations_title_length", $"char_length(title) BETWEEN 1 AND {Operation.MaxTitleLength}");
            t.HasCheckConstraint("ck_operations_mandatory",
                $"(type = '{OperationTypes.Expense}' AND is_mandatory IS NOT NULL) OR " +
                $"(type <> '{OperationTypes.Expense}' AND is_mandatory IS NULL)");

            t.HasCheckConstraint("ck_operations_transfer_wallets",
                $"(type = '{OperationTypes.Transfer}' AND to_wallet_id IS NOT NULL AND to_wallet_id <> wallet_id) OR " +
                $"(type <> '{OperationTypes.Transfer}' AND to_wallet_id IS NULL)");
            t.HasCheckConstraint("ck_operations_transfer_no_category",
                $"type <> '{OperationTypes.Transfer}' OR (category_id IS NULL AND subcategory_id IS NULL)");
            t.HasCheckConstraint("ck_operations_to_amount", "to_amount IS NULL OR to_amount > 0");
            t.HasCheckConstraint("ck_operations_conversion_rate", "exchange_rate IS NULL OR exchange_rate > 0");
            t.HasCheckConstraint("ck_operations_conversion_together",
                "(to_amount IS NULL AND exchange_rate IS NULL AND rate_date IS NULL) OR " +
                $"(type = '{OperationTypes.Transfer}' AND to_amount IS NOT NULL AND exchange_rate IS NOT NULL AND rate_date IS NOT NULL)");
            t.HasCheckConstraint("ck_operations_recurring_has_date",
                "recurring_operation_id IS NULL OR scheduled_for IS NOT NULL");
        });

        b.HasKey(o => o.Id);
        b.Property(o => o.Id).HasColumnName("id").UseSequence("operations_id_seq");
        b.Property(o => o.WalletId).HasColumnName("wallet_id");
        b.Property(o => o.ToWalletId).HasColumnName("to_wallet_id");
        b.Property(o => o.Type).HasColumnName("type").HasMaxLength(10).IsRequired();
        b.Property(o => o.Title).HasColumnName("title").HasMaxLength(Operation.MaxTitleLength).IsRequired();
        b.Property(o => o.Amount).HasColumnName("amount").HasColumnType("numeric(18,2)");
        b.Property(o => o.OccurredAt).HasColumnName("occurred_at")
            .HasColumnType("timestamptz").HasDefaultValueSql("now()");
        b.Property(o => o.CategoryId).HasColumnName("category_id");
        b.Property(o => o.SubcategoryId).HasColumnName("subcategory_id");
        b.Property(o => o.IsMandatory).HasColumnName("is_mandatory");
        b.Property(o => o.Comment).HasColumnName("comment").HasMaxLength(Operation.MaxCommentLength);
        b.Property(o => o.TaxAmount).HasColumnName("tax_amount").HasColumnType("numeric(18,2)");
        b.Property(o => o.ToAmount).HasColumnName("to_amount").HasColumnType("numeric(18,2)");
        b.Property(o => o.ConversionRate).HasColumnName("exchange_rate").HasColumnType("numeric(18,8)");
        b.Property(o => o.RateDate).HasColumnName("rate_date").HasColumnType("date");
        b.Property(o => o.RecurringOperationId).HasColumnName("recurring_operation_id");
        b.Property(o => o.ScheduledFor).HasColumnName("scheduled_for").HasColumnType("date");

        b.HasOne(o => o.Wallet).WithMany().HasForeignKey(o => o.WalletId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(o => o.ToWallet).WithMany().HasForeignKey(o => o.ToWalletId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(o => o.Category).WithMany().HasForeignKey(o => o.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(o => o.RecurringOperation).WithMany().HasForeignKey(o => o.RecurringOperationId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasOne(o => o.Subcategory).WithMany()
            .HasForeignKey(o => new { o.SubcategoryId, o.CategoryId })
            .HasPrincipalKey(s => new { s.Id, s.ParentId })
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(o => new { o.WalletId, o.OccurredAt }).HasDatabaseName("ix_operations_wallet_date");
        b.HasIndex(o => o.ToWalletId).HasDatabaseName("ix_operations_to_wallet");
        b.HasIndex(o => o.CategoryId).HasDatabaseName("ix_operations_category");
        b.HasIndex(o => o.SubcategoryId).HasDatabaseName("ix_operations_subcategory");
        b.HasIndex(o => new { o.RecurringOperationId, o.ScheduledFor }).IsUnique()
            .HasFilter("recurring_operation_id IS NOT NULL")
            .HasDatabaseName("ux_operations_recurring_date");
    }
}