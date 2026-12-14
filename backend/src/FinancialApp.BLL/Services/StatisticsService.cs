using FinancialApp.BLL.Models;
using FinancialApp.DAL.Repositories;
using FinancialApp.DB.Entities;

namespace FinancialApp.BLL.Services;

public class StatisticsService(
    IOperationRepository operations,
    IUserRepository users,
    IExchangeRateRepository rates,
    IMonthRule months) : IStatisticsService
{
    public const string NoCategoryName = "No category";

    public async Task<ServiceResult<MonthFigures>> GetMonthFiguresAsync(int userId, DateOnly month, CancellationToken ct = default)
    {
        var primary = await users.GetPrimaryCurrencyAsync(userId, ct);
        if (primary is null)
            return ServiceResult<MonthFigures>.Refused(UserSettingsService.NoPrimaryCurrencyMessage);

        month = Months.FirstDay(month);

        var list = await operations.GetIncomesAndExpensesAsync(userId, month, month.AddMonths(1), ct);

        var today = months.Today;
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
                    .Select(s => new SubcategorySpendingDto(s.Key, s.First().Operation.SubcategoryName!, s.Sum(o => o.Amount), s.Count()))
                    .OrderByDescending(s => s.Total).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                return new CategorySpendingDto(g.Key, first.CategoryName ?? NoCategoryName, first.CategoryIcon,
                    g.Sum(o => o.Amount), subcategories, g.Count());
            })
            .OrderByDescending(c => c.Total).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return ServiceResult<MonthSpendingDto>.Ok(
            new MonthSpendingDto(Months.ToText(f.Month), f.Currency, f.TotalExpenses, categories, f.Expenses.Count));
    }

    public async Task<ServiceResult<MonthIncomeDto>> GetIncomeAsync(int userId, DateOnly month, CancellationToken ct = default)
    {
        var figures = await GetMonthFiguresAsync(userId, month, ct);
        if (figures.Status != ResultStatus.Ok)
            return new ServiceResult<MonthIncomeDto>(figures.Status, Message: figures.Message);

        var f = figures.Value!;
        var categories = f.Incomes
            .GroupBy(o => o.Operation.CategoryId)
            .Select(g =>
            {
                var first = g.First().Operation;
                return new CategoryIncomeDto(g.Key, first.CategoryName ?? NoCategoryName, first.CategoryIcon,
                    g.Sum(o => o.Amount), g.Count());
            })
            .OrderByDescending(c => c.Total).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return ServiceResult<MonthIncomeDto>.Ok(
            new MonthIncomeDto(Months.ToText(f.Month), f.Currency, f.TotalIncome, f.Incomes.Count, categories));
    }

    public async Task<ServiceResult<YearOverviewDto>> GetYearAsync(int userId, int year, CancellationToken ct = default)
    {
        var perMonth = new List<(DateOnly First, MonthSummaryDto Summary)>();
        var currency = "";
        for (var m = 1; m <= 12; m++)
        {
            var first = new DateOnly(year, m, 1);
            var figures = await GetMonthFiguresAsync(userId, first, ct);
            if (figures.Status != ResultStatus.Ok)
                return new ServiceResult<YearOverviewDto>(figures.Status, Message: figures.Message);

            currency = figures.Value!.Currency;
            perMonth.Add((first, ToSummary(figures.Value!)));
        }

        // The totals include the month in progress. Positive months, the best month
        // and the average spending count closed months only.
        var closed = perMonth.Where(p => months.IsClosed(p.First)).Select(p => p.Summary).ToList();
        var best = closed.Count == 0 ? null : closed.MaxBy(s => s.Result);

        var totalIncome = perMonth.Sum(p => p.Summary.Income);
        var totalExpenses = perMonth.Sum(p => p.Summary.Expenses);

        return ServiceResult<YearOverviewDto>.Ok(new YearOverviewDto(
            year,
            currency,
            perMonth.Select(p => p.Summary).ToList(),
            totalIncome,
            totalExpenses,
            totalIncome - totalExpenses,
            closed.Count(s => s.Result > 0),
            closed.Count,
            best is null ? null : new BestMonthDto(best.Month, best.Result),
            closed.Count == 0 ? 0 : Math.Round(closed.Sum(s => s.Expenses) / closed.Count, 2)));
    }
}