using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinancialApp.DB.Configs;

public class RateJobRunConfig : IEntityTypeConfiguration<RateJobRun>
{
    public void Configure(EntityTypeBuilder<RateJobRun> b)
    {
        b.ToTable("rate_job_runs", t =>
        {
            t.HasCheckConstraint("ck_rate_job_runs_id_range",
                $"id BETWEEN {IdRanges.RateJobRunsStart} AND {IdRanges.RateJobRunsEnd}");
            t.HasCheckConstraint("ck_rate_job_runs_status",
                $"status IN ({string.Join(", ", RateJobStatuses.All.Select(s => $"'{s}'"))})");
            t.HasCheckConstraint("ck_rate_job_runs_attempts", "attempts >= 1");
            t.HasCheckConstraint("ck_rate_job_runs_result",
                $"(status = '{RateJobStatuses.Succeeded}' AND rate_date IS NOT NULL AND error IS NULL) OR " +
                $"(status = '{RateJobStatuses.Failed}' AND rate_date IS NULL AND error IS NOT NULL)");
        });

        b.HasKey(r => r.Id);
        b.Property(r => r.Id).HasColumnName("id").UseSequence("rate_job_runs_id_seq");
        b.Property(r => r.StartedAt).HasColumnName("started_at").HasColumnType("timestamptz");
        b.Property(r => r.FinishedAt).HasColumnName("finished_at").HasColumnType("timestamptz");
        b.Property(r => r.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
        b.Property(r => r.Attempts).HasColumnName("attempts");
        b.Property(r => r.RateDate).HasColumnName("rate_date").HasColumnType("date");
        b.Property(r => r.Error).HasColumnName("error").HasMaxLength(RateJobRun.MaxErrorLength);

        b.HasIndex(r => r.StartedAt).HasDatabaseName("ix_rate_job_runs_started_at");
    }
}
