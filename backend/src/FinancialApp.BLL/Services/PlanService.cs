using System.Text.Json;
using FinancialApp.BLL.Models;
using FinancialApp.DAL.Repositories;
using FinancialApp.DB.Entities;

namespace FinancialApp.BLL.Services;

public class PlanService(
    IPlanRepository plans,
    ICategoryRepository categories,
    IUserRepository users,
    IStatisticsService statistics) : IPlanService
{
    public const string CategoryNotFoundMessage = "Category not found.";

    /// <summary>Largest value that fits the numeric(18,2) column.</summary>
    private const decimal MaxAmount = 9_999_999_999_999_999.99m;

    public async Task<ServiceResult<PlanDto>> GetAsync(int userId, string? month, CancellationToken ct = default)
    {
        var context = await StartAsync(userId, month, ct);
        if (context.Error is not null) return context.Error;

        return ServiceResult<PlanDto>.Ok(await BuildAsync(userId, context.Month, context.Currency!, ct));
    }

    public async Task<ServiceResult<PlanDto>> SetLimitAsync(
        int userId, string? month, int categoryId, PlanAmountRequest request, CancellationToken ct = default)
    {
        var context = await StartAsync(userId, month, ct);
        if (context.Error is not null) return context.Error;

        var category = await categories.GetForUserAsync(categoryId, userId, ct);
        if (category is null)
            return ServiceResult<PlanDto>.NotFound(CategoryNotFoundMessage);

        var errors = new FieldErrors();
        if (category.Kind != CategoryKinds.Expense)
            errors.Add("categoryId", $"\"{category.Name}\" is an income category. Only expense categories have a limit.");
        var amount = ValidateAmount(request.Amount, "amount", errors);
        if (errors.Any)
            return ServiceResult<PlanDto>.Invalid(errors.ToDictionary());

        await plans.SaveAsync(userId, context.Month, plan => SetItem(plan, category.Id, amount),
            new { Month = Months.ToText(context.Month), Limit = new { CategoryId = category.Id, Amount = amount } }, ct);

        return ServiceResult<PlanDto>.Ok(await BuildAsync(userId, context.Month, context.Currency!, ct));
    }

    public async Task<ServiceResult<PlanDto>> SaveAsync(int userId, string? month, SavePlanRequest request, CancellationToken ct = default)
    {
        var context = await StartAsync(userId, month, ct);
        if (context.Error is not null) return context.Error;

        var errors = new FieldErrors();
        var limits = await ValidateItemsAsync(userId, request.Limits, "limits", CategoryKinds.Expense, errors, ct);
        if (errors.Any)
            return ServiceResult<PlanDto>.Invalid(errors.ToDictionary());

        var expenseIds = await CategoryIdsAsync(userId, CategoryKinds.Expense, ct);
        await plans.SaveAsync(userId, context.Month, plan =>
            {
                if (limits is not null) ReplaceItems(plan, expenseIds, limits);
            },
            new { Month = Months.ToText(context.Month), Limits = limits?.Select(l => new { CategoryId = l.Key, Amount = l.Value }) }, ct);

        return ServiceResult<PlanDto>.Ok(await BuildAsync(userId, context.Month, context.Currency!, ct));
    }

    /// <summary>Checks the month and that the user has a primary currency.</summary>
    private async Task<(DateOnly Month, string? Currency, ServiceResult<PlanDto>? Error)> StartAsync(
        int userId, string? month, CancellationToken ct)
    {
        if (!Months.TryParse(month, out var firstDay))
            return (default, null, ServiceResult<PlanDto>.Invalid("month", Months.InvalidMessage(month)));

        var currency = await users.GetPrimaryCurrencyAsync(userId, ct);
        if (currency is null)
            return (firstDay, null, ServiceResult<PlanDto>.Refused(UserSettingsService.NoPrimaryCurrencyMessage));

        return (firstDay, currency, null);
    }

    private async Task<PlanDto> BuildAsync(int userId, DateOnly month, string currency, CancellationToken ct)
    {
        var plan = await plans.GetAsync(userId, month, ct);
        var planned = plan?.Items.ToDictionary(i => i.CategoryId, i => i.Amount) ?? [];
        var expenseCategories = await categories.GetByUserAsync(userId, CategoryKinds.Expense, ct);

        // The plan is still shown when the spending cannot be converted; only "spent" is missing then.
        var figures = await statistics.GetMonthFiguresAsync(userId, month, ct);
        var f = figures.Value;

        var expenses = expenseCategories
            .Select(c => Expense(c, planned.GetValueOrDefault(c.Id), f?.SpentIn(c.Id)))
            .ToList();

        return new PlanDto(Months.ToText(month), currency, plan is not null, expenses, f is null ? figures.Message : null);
    }

    private static PlanExpenseDto Expense(Category c, decimal? planned, decimal? spent)
    {
        decimal? difference = planned - spent;
        return new PlanExpenseDto(c.Id, c.Name, c.Icon, planned, spent, difference,
            difference is null ? null : Math.Max(difference.Value, 0),
            difference is null ? null : Math.Max(-difference.Value, 0));
    }

    /// <summary>
    /// Checks a list of { categoryId, amount }: each category must be one of the user's categories of
    /// <paramref name="kind"/> and appear once. Returns category id → amount, or null when the list was not sent.
    /// </summary>
    private async Task<Dictionary<int, decimal?>?> ValidateItemsAsync(
        int userId, IReadOnlyList<PlanItemRequest>? items, string field, string kind, FieldErrors errors, CancellationToken ct)
    {
        if (items is null) return null;

        var own = (await categories.GetByUserAsync(userId, null, ct)).ToDictionary(c => c.Id);
        var result = new Dictionary<int, decimal?>();
        for (var i = 0; i < items.Count; i++)
        {
            var prefix = $"{field}[{i}]";
            var amount = ValidateAmount(items[i]?.Amount, $"{prefix}.amount", errors);

            var idValue = items[i]?.CategoryId;
            if (idValue is not { ValueKind: JsonValueKind.Number } || !idValue.Value.TryGetInt32(out var categoryId))
            {
                errors.Add($"{prefix}.categoryId", "Category id is required and must be a whole number.");
                continue;
            }

            if (!own.TryGetValue(categoryId, out var category))
                errors.Add($"{prefix}.categoryId", CategoryNotFoundMessage);
            else if (category.Kind != kind)
                errors.Add($"{prefix}.categoryId", $"\"{category.Name}\" is an {category.Kind} category, not an {kind} category.");
            else if (!result.TryAdd(categoryId, amount))
                errors.Add($"{prefix}.categoryId", $"\"{category.Name}\" is in the list twice.");
        }
        return result;
    }

    private static decimal? ValidateAmount(JsonElement? value, string field, FieldErrors errors)
    {
        if (value is null || value.Value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            return null;

        if (value.Value.ValueKind != JsonValueKind.Number || !value.Value.TryGetDecimal(out var amount))
        {
            errors.Add(field, "Amount must be a number.");
            return null;
        }

        if (amount < 0)
            errors.Add(field, "Amount must be 0 or more.");
        else if (amount != decimal.Round(amount, 2))
            errors.Add(field, "Amount can have at most 2 decimals.");
        else if (amount > MaxAmount)
            errors.Add(field, "Amount is too large.");

        return amount;
    }

    private static void SetItem(Plan plan, int categoryId, decimal? amount)
    {
        var item = plan.Items.FirstOrDefault(i => i.CategoryId == categoryId);
        if (item is null) plan.Items.Add(new PlanItem { CategoryId = categoryId, Amount = amount });
        else item.Amount = amount;
    }

    /// <summary>Replaces the items of the categories in <paramref name="ofKind"/> (one kind); the other kind stays as it is.</summary>
    private static void ReplaceItems(Plan plan, IReadOnlySet<int> ofKind, Dictionary<int, decimal?> items)
    {
        plan.Items.RemoveAll(i => ofKind.Contains(i.CategoryId) && !items.ContainsKey(i.CategoryId));
        foreach (var (categoryId, amount) in items)
            SetItem(plan, categoryId, amount);
    }

    private async Task<IReadOnlySet<int>> CategoryIdsAsync(int userId, string kind, CancellationToken ct) =>
        (await categories.GetByUserAsync(userId, kind, ct)).Select(c => c.Id).ToHashSet();
}
