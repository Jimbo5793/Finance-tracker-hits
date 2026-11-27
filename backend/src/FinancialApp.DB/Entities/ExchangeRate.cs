namespace FinancialApp.DB.Entities;

public class ExchangeRate
{
    public int Id { get; set; }
    public string CurrencyCode { get; set; } = "";
    public DateOnly RateDate { get; set; }
    /// <summary>Stored with 8 decimals, exactly as received.</summary>
    public decimal Rate { get; set; }
    /// <summary>When the row was saved. Filled in by the database.</summary>
    public DateTime FetchedAt { get; set; }

    public Currency? Currency { get; set; }
}