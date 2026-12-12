using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinancialApp.DB.Configs;

public class PlanItemConfig : IEntityTypeConfiguration<PlanItem>
{
    public void Configure(EntityTypeBuilder<PlanItem> b)
    {
        b.ToTable("plan_items", t =>
        {
            t.HasCheckConstraint("ck_plan_items_id_range", $"id BETWEEN {IdRanges.PlanItemsStart} AND {IdRanges.PlanItemsEnd}");
            // NULL is "not set" and passes; 0 is allowed.
            t.HasCheckConstraint("ck_plan_items_amount", "amount >= 0");
        });

        b.HasKey(i => i.Id);
        b.Property(i => i.Id).HasColumnName("id").UseSequence("plan_items_id_seq");
        b.Property(i => i.PlanId).HasColumnName("plan_id");
        b.Property(i => i.CategoryId).HasColumnName("category_id");
        b.Property(i => i.Amount).HasColumnName("amount").HasColumnType("numeric(18,2)");

        b.HasOne(i => i.Plan).WithMany(p => p.Items).HasForeignKey(i => i.PlanId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(i => i.Category).WithMany().HasForeignKey(i => i.CategoryId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(i => new { i.PlanId, i.CategoryId }).IsUnique().HasDatabaseName("ux_plan_items_plan_category");
        b.HasIndex(i => i.CategoryId).HasDatabaseName("ix_plan_items_category");
    }
}
