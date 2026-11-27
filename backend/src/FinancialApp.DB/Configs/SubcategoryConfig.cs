using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinancialApp.DB.Configs;

public class SubcategoryConfig : IEntityTypeConfiguration<Subcategory>
{
    public void Configure(EntityTypeBuilder<Subcategory> b)
    {
        b.ToTable("subcategories", t =>
        {
            t.HasCheckConstraint("ck_subcategories_id_range",
                $"id BETWEEN {IdRanges.SubcategoriesStart} AND {IdRanges.SubcategoriesEnd}");
            t.HasCheckConstraint("ck_subcategories_name_length", "char_length(name) BETWEEN 1 AND 30");
        });

        b.HasKey(s => s.Id);
        b.HasAlternateKey(s => new { s.Id, s.ParentId }).HasName("ak_subcategories_id_parent");

        b.Property(s => s.Id).HasColumnName("id").UseSequence("subcategories_id_seq");
        b.Property(s => s.ParentId).HasColumnName("parent_id");
        b.Property(s => s.Name).HasColumnName("name").HasColumnType("citext").IsRequired();
        b.Property(s => s.IsMandatory).HasColumnName("is_mandatory");

        b.HasOne(s => s.Parent).WithMany(c => c.Subcategories).HasForeignKey(s => s.ParentId)
            .OnDelete(DeleteBehavior.Restrict);

        // The same name is fine under another parent. It is not fine twice under one parent, whatever the capitalisation.
        b.HasIndex(s => new { s.ParentId, s.Name }).IsUnique().HasDatabaseName("ux_subcategories_parent_name");
    }
}