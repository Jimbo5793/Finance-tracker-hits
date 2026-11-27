using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinancialApp.DB.Configs;

public class ExchangeRateConfig : IEntityTypeConfiguration<ExchangeRate>
{
    public void Configure(EntityTypeBuilder<ExchangeRate> b)
    {
        b.ToTable("exchange_rates", t =>
        {
            t.HasCheckConstraint("ck_exchange_rates_id_range",
                $"id BETWEEN {IdRanges.ExchangeRatesStart} AND {IdRanges.ExchangeRatesEnd}");
            t.HasCheckConstraint("ck_exchange_rates_rate", "rate > 0");
        });

        b.HasKey(r => r.Id);
        b.Property(r => r.Id).HasColumnName("id").UseSequence("exchange_rates_id_seq");
        b.Property(r => r.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(r => r.RateDate).HasColumnName("rate_date").HasColumnType("date");
        b.Property(r => r.Rate).HasColumnName("rate").HasColumnType("numeric(18,8)");
        b.Property(r => r.FetchedAt).HasColumnName("fetched_at")
            .HasColumnType("timestamptz").HasDefaultValueSql("now()");

        b.HasOne(r => r.Currency).WithMany().HasForeignKey(r => r.CurrencyCode).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(r => new { r.CurrencyCode, r.RateDate }).IsUnique().HasDatabaseName("ux_exchange_rates_currency_date");
    }
}