namespace FinancialApp.DB.Entities;

public class Operation
{
    public const int MaxCommentLength = 200;
    public const int MaxTitleLength = 100;

    public int Id { get; set; }
    public int WalletId { get; set; }
    public int? ToWalletId { get; set; }
    public string Type { get; set; } = OperationTypes.Expense;
    public string Title { get; set; } = "";
    public decimal Amount { get; set; }
    public DateTime OccurredAt { get; set; }
    public int? CategoryId { get; set; }
    public int? SubcategoryId { get; set; }
    public bool? IsMandatory { get; set; }
    public string? Comment { get; set; }
    public decimal? TaxAmount { get; set; }
    public decimal? ToAmount { get; set; }
    public decimal? ConversionRate { get; set; }
    public DateOnly? RateDate { get; set; }
    public int? RecurringOperationId { get; set; }
    public DateOnly? ScheduledFor { get; set; }

    public Wallet? Wallet { get; set; }
    public Wallet? ToWallet { get; set; }
    public Category? Category { get; set; }
    public Subcategory? Subcategory { get; set; }
    public RecurringOperation? RecurringOperation { get; set; }
}