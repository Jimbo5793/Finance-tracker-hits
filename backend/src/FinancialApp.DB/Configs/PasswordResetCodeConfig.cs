using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinancialApp.DB.Configs;

public class PasswordResetCodeConfig : IEntityTypeConfiguration<PasswordResetCode>
{
    public void Configure(EntityTypeBuilder<PasswordResetCode> b)
    {
        b.ToTable("password_reset_codes", t =>
        {
            t.HasCheckConstraint("ck_password_reset_codes_id_range",
                $"id BETWEEN {IdRanges.PasswordResetCodesStart} AND {IdRanges.PasswordResetCodesEnd}");
            t.HasCheckConstraint("ck_password_reset_codes_email_format", "email LIKE '%@%' AND char_length(email) <= 255");
            t.HasCheckConstraint("ck_password_reset_codes_failed_attempts",
                $"failed_attempts BETWEEN 0 AND {PasswordResetCode.MaxFailedAttempts}");
        });

        b.HasKey(p => p.Id);
        b.Property(p => p.Id).HasColumnName("id").UseSequence("password_reset_codes_id_seq");
        b.Property(p => p.Email).HasColumnName("email").HasColumnType("citext").IsRequired();
        b.Property(p => p.CodeHash).HasColumnName("code_hash").IsRequired();
        b.Property(p => p.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamptz");
        b.Property(p => p.UsedAt).HasColumnName("used_at").HasColumnType("timestamptz");
        b.Property(p => p.FailedAttempts).HasColumnName("failed_attempts");
        b.Property(p => p.CreatedAt).HasColumnName("created_at")
            .HasColumnType("timestamptz").HasDefaultValueSql("now()");

        b.HasIndex(p => p.Email).IsUnique().HasDatabaseName("ux_password_reset_codes_email");
    }
}