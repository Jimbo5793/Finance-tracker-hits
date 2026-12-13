using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinancialApp.DB.Configs;

public class PlanConfig : IEntityTypeConfiguration<Plan>
{
    public void Configure(EntityTypeBuilder<Plan> b)
    {
        b.ToTable("plans", t =>
        {
            t.HasCheckConstraint("ck_plans_id_range", $"id BETWEEN {IdRanges.PlansStart} AND {IdRanges.PlansEnd}");
            t.HasCheckConstraint("ck_plans_month_first_day", "EXTRACT(DAY FROM month) = 1");
            t.HasCheckConstraint("ck_plans_savings_target", "savings_target >= 0");
        });

        b.HasKey(p => p.Id);
        b.Property(p => p.Id).HasColumnName("id").UseSequence("plans_id_seq");
        b.Property(p => p.UserId).HasColumnName("user_id");
        b.Property(p => p.Month).HasColumnName("month").HasColumnType("date");
        b.Property(p => p.Currency).HasColumnName("currency").HasMaxLength(3).IsRequired();
        b.Property(p => p.SavingsTarget).HasColumnName("savings_target").HasColumnType("numeric(18,2)");
        b.Property(p => p.ConfirmedAt).HasColumnName("confirmed_at").HasColumnType("timestamptz");
        b.Property(p => p.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").HasDefaultValueSql("now()");
        b.Property(p => p.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").HasDefaultValueSql("now()");

        b.HasOne(p => p.User).WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(p => new { p.UserId, p.Month }).IsUnique().HasDatabaseName("ux_plans_user_month");
    }
}
