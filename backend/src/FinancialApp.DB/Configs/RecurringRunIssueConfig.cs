using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinancialApp.DB.Configs;

public class RecurringRunIssueConfig : IEntityTypeConfiguration<RecurringRunIssue>
{
    public void Configure(EntityTypeBuilder<RecurringRunIssue> b)
    {
        var statuses = string.Join(", ", RunIssueStatuses.All.Select(s => $"'{s}'"));

        b.ToTable("recurring_run_issues", t =>
        {
            t.HasCheckConstraint("ck_recurring_run_issues_id_range",
                $"id BETWEEN {IdRanges.RecurringRunIssuesStart} AND {IdRanges.RecurringRunIssuesEnd}");
            t.HasCheckConstraint("ck_recurring_run_issues_status", $"status IN ({statuses})");
            t.HasCheckConstraint("ck_recurring_run_issues_attempts", "attempts >= 0");
            t.HasCheckConstraint("ck_recurring_run_issues_error_length",
                $"char_length(error) <= {RecurringRunIssue.MaxErrorLength}");
        });

        b.HasKey(i => i.Id);
        b.Property(i => i.Id).HasColumnName("id").UseSequence("recurring_run_issues_id_seq");
        b.Property(i => i.RecurringOperationId).HasColumnName("recurring_operation_id");
        b.Property(i => i.RunDate).HasColumnName("run_date").HasColumnType("date");
        b.Property(i => i.Status).HasColumnName("status").HasMaxLength(12).IsRequired();
        b.Property(i => i.Attempts).HasColumnName("attempts");
        b.Property(i => i.Error).HasColumnName("error").HasMaxLength(RecurringRunIssue.MaxErrorLength);
        b.Property(i => i.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").HasDefaultValueSql("now()");
        b.Property(i => i.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").HasDefaultValueSql("now()");

        b.HasOne(i => i.RecurringOperation).WithMany().HasForeignKey(i => i.RecurringOperationId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(i => new { i.RecurringOperationId, i.RunDate }).IsUnique().HasDatabaseName("ux_recurring_run_issues_run");
        b.HasIndex(i => i.Status).HasDatabaseName("ix_recurring_run_issues_status");
    }
}