using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinancialApp.DB.Configs;

public class PendingSignupConfig : IEntityTypeConfiguration<PendingSignup>
{
    public void Configure(EntityTypeBuilder<PendingSignup> b)
    {
        b.ToTable("pending_signups", t =>
        {
            t.HasCheckConstraint("ck_pending_signups_id_range",
                $"id BETWEEN {IdRanges.PendingSignupsStart} AND {IdRanges.PendingSignupsEnd}");
            t.HasCheckConstraint("ck_pending_signups_email_format", "email LIKE '%@%' AND char_length(email) <= 255");
            // same rule as users.username
            t.HasCheckConstraint("ck_pending_signups_username_format",
                "char_length(username) BETWEEN 3 AND 30 AND username !~ '[@[:space:]]'");
            t.HasCheckConstraint("ck_pending_signups_failed_attempts",
                $"failed_attempts BETWEEN 0 AND {PendingSignup.MaxFailedAttempts}");
        });

        b.HasKey(p => p.Id);
        b.Property(p => p.Id).HasColumnName("id").UseSequence("pending_signups_id_seq");
        b.Property(p => p.Email).HasColumnName("email").HasColumnType("citext").IsRequired();
        b.Property(p => p.Username).HasColumnName("username").HasColumnType("citext").IsRequired();
        b.Property(p => p.PasswordHash).HasColumnName("password_hash").IsRequired();
        b.Property(p => p.CodeHash).HasColumnName("code_hash").IsRequired();
        b.Property(p => p.FailedAttempts).HasColumnName("failed_attempts");
        b.Property(p => p.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamptz");
        b.Property(p => p.CreatedAt).HasColumnName("created_at")
            .HasColumnType("timestamptz").HasDefaultValueSql("now()");

        b.HasIndex(p => p.Email).IsUnique().HasDatabaseName("ux_pending_signups_email");
    }
}
