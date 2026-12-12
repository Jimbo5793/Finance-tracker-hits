using FinancialApp.BLL.Models;
using FinancialApp.DAL.Repositories;
using FinancialApp.DB.Entities;

namespace FinancialApp.BLL.Services;

public class StatisticsService(
    IOperationRepository operations,
    IUserRepository users,
    IExchangeRateRepository rates,
    TimeProvider time) : IStatisticsService
{
    public const string NoCategoryName = "No category";

    public async Task<ServiceResult<MonthFigures>> GetMonthFiguresAsync(int userId, DateOnly month, CancellationToken ct = default)
    {
        var primary = await users.GetPrimaryCurrencyAsync(userId, ct);
        if (primary is null)
            return ServiceResult<MonthFigures>.Refused(UserSettingsService.NoPrimaryCurrencyMessage);

        month = Months.FirstDay(month);
        var list = await operations.GetIncomesAndExpensesAsync(userId, month, month.AddMonths(1), ct);

        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var upTo = list.Count == 0 ? today : new[] { today, list.Max(o => o.Date) }.Max();
        var table = await RateTable.LoadAsync(rates, list.Select(o => o.Currency).Append(primary), upTo, ct);

        var converted = new List<ConvertedOperation>();
        var missing = new SortedSet<string>();
        foreach (var operation in list)
        {
            var amount = table.Convert(operation.Amount, operation.Currency, primary, operation.Date);
            if (amount is null) missing.Add(operation.Currency);
            else converted.Add(new ConvertedOperation(operation, amount.Value));
        }

        // Never totals that leave operations out.
        if (missing.Count > 0)
            return ServiceResult<MonthFigures>.Refused(
                $"There is no exchange rate for {string.Join(", ", missing)}, so the operations of {Months.ToText(month)} cannot be shown in {primary}.");

        return ServiceResult<MonthFigures>.Ok(new MonthFigures(month, primary,
            converted.Where(o => o.Operation.Type == OperationTypes.Expense).ToList(),
            converted.Where(o => o.Operation.Type == OperationTypes.Income).ToList()));
    }

    public async Task<ServiceResult<MonthSummaryDto>> GetSummaryAsync(int userId, DateOnly month, CancellationToken ct = default)
    {
        var figures = await GetMonthFiguresAsync(userId, month, ct);
        if (figures.Status != ResultStatus.Ok)
            return new ServiceResult<MonthSummaryDto>(figures.Status, Message: figures.Message);

        return ServiceResult<MonthSummaryDto>.Ok(ToSummary(figures.Value!));
    }

    public static MonthSummaryDto ToSummary(MonthFigures f) =>
        new(Months.ToText(f.Month), f.Currency, f.TotalIncome, f.TotalExpenses, f.TotalIncome - f.TotalExpenses);

    public async Task<ServiceResult<MonthSpendingDto>> GetSpendingAsync(int userId, DateOnly month, CancellationToken ct = default)
    {
        var figures = await GetMonthFiguresAsync(userId, month, ct);
        if (figures.Status != ResultStatus.Ok)
            return new ServiceResult<MonthSpendingDto>(figures.Status, Message: figures.Message);

        var f = figures.Value!;
        var categories = f.Expenses
            .GroupBy(o => o.Operation.CategoryId)
            .Select(g =>
            {
                var first = g.First().Operation;
                var subcategories = g
                    .Where(o => o.Operation.SubcategoryId is not null)
                    .GroupBy(o => o.Operation.SubcategoryId!.Value)
                    .Select(s => new SubcategorySpendingDto(s.Key, s.First().Operation.SubcategoryName!, s.Sum(o => o.Amount)))
                    .OrderByDescending(s => s.Total).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                return new CategorySpendingDto(g.Key, first.CategoryName ?? NoCategoryName, first.CategoryIcon,
                    g.Sum(o => o.Amount), subcategories);
            })
            .OrderByDescending(c => c.Total).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return ServiceResult<MonthSpendingDto>.Ok(new MonthSpendingDto(Months.ToText(f.Month), f.Currency, f.TotalExpenses, categories));
    }
}
