namespace FinancialApp.BLL.Models;

public class RecurringJobOptions
{
    public const string Section = "RecurringJob";

    public bool Enabled { get; set; } = true;
    public TimeOnly RunAt { get; set; } = new(9, 0);
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromMinutes(5);
    public int MaxAttempts { get; set; } = 3;
}