namespace FinancialApp.BLL.Services;

public record RecurringJobResult(int Recorded, int Missed, int Failed);

public interface IRecurringJob
{
    Task<RecurringJobResult> RunAsync(DateTimeOffset now, CancellationToken ct = default);
}