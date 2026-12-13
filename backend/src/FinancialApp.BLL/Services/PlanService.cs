using System.Text.Json;
using FinancialApp.BLL.Models;
using FinancialApp.DAL.Repositories;
using FinancialApp.DB.Entities;

namespace FinancialApp.BLL.Services;

public class PlanService(
    IPlanRepository plans,
    ICategoryRepository categories,
    IUserRepository users,
    IStatisticsService statistics,
    IMonthRule months,
    TimeProvider time) : IPlanService
{
    public const string CategoryNotFoundMessage = "Category not found.";

    public static string ClosedMonthMessage(DateOnly month) =>
        $"The plan of {Months.ToText(month)} cannot be changed because the month is closed. Months before the current month are closed.";

    /// <summary>Largest value that fits the numeric(18,2) column.</summary>
    private const decimal MaxAmount = 9_999_999_999_999_999.99m;

    public async Task<IReadOnlyList<PlanListItemDto>> GetAllAsync(int userId, CancellationToken ct = default)
    {
        var kinds = (await categories.GetByUserAsync(userId, null, ct)).ToDictionary(c => c.Id, c => c.Kind);
        return (await plans.GetAllAsync(userId, ct))
            .Select(p => new PlanListItemDto(
                Months.ToText(p.Month),
                p.Items.Where(i => kinds.GetValueOrDefault(i.CategoryId) == CategoryKinds.Expense).Sum(i => i.Amount ?? 0),
                p.Items.Where(i => kinds.GetValueOrDefault(i.CategoryId) == CategoryKinds.Income).Sum(i => i.Amount ?? 0),
                p.SavingsTarget))
            .ToList();
    }

    public async Task<ServiceResult<PlanDto>> GetAsync(int userId, string? month, CancellationToken ct = default)
    {
        var context = await StartAsync(userId, month, ct);
        if (context.Error is not null) return context.Error;

        return ServiceResult<PlanDto>.Ok(await BuildAsync(userId, context.Month, context.Currency!, ct));
    }

    public Task<ServiceResult<PlanDto>> GetCurrentAsync(int userId, CancellationToken ct = default) =>
        GetAsync(userId, Months.ToText(months.CurrentMonth), ct);

    public async Task<ServiceResult<PlanDto>> CreateCurrentAsync(int userId, CancellationToken ct = default)
    {
        var month = Months.ToText(months.CurrentMonth);
        var context = await StartAsync(userId, month, ct, forChange: true);
        if (context.Error is not null) return context.Error;

        // A plan that exists is the answer; it is not created again and nothing is written.
        if (await plans.GetAsync(userId, context.Month, ct) is null)
            await plans.SaveAsync(userId, context.Month, _ => { }, new { Month = month }, ct, AuditActions.PlanCreated);

        return ServiceResult<PlanDto>.Ok(await BuildAsync(userId, context.Month, context.Currency!, ct));
    }

    public async Task<ServiceResult<PlanDto>> ConfirmAsync(int userId, string? month, CancellationToken ct = default)
    {
        var context = await StartAsync(userId, month, ct, forChange: true);
        if (context.Error is not null) return context.Error;

        var existing = await plans.GetAsync(userId, context.Month, ct);
        if (existing?.ConfirmedAt is null)
        {
            var now = time.GetUtcNow().UtcDateTime;
            await plans.SaveAsync(userId, context.Month, plan => plan.ConfirmedAt ??= now,
                new { Month = Months.ToText(context.Month) }, ct, AuditActions.PlanConfirmed);
        }

        return ServiceResult<PlanDto>.Ok(await BuildAsync(userId, context.Month, context.Currency!, ct));
    }

    public Task<ServiceResult<PlanDto>> SetLimitAsync(
        int userId, string? month, int categoryId, PlanAmountRequest request, CancellationToken ct = default) =>
        SetItemAsync(userId, month, categoryId, request, CategoryKinds.Expense, ct);

    public Task<ServiceResult<PlanDto>> SetExpectedIncomeAsync(
        int userId, string? month, int categoryId, PlanAmountRequest request, CancellationToken ct = default) =>
        SetItemAsync(userId, month, categoryId, request, CategoryKinds.Income, ct);

    /// <summary>The limit of an expense category, or the expected income of an income category.</summary>
    private async Task<ServiceResult<PlanDto>> SetItemAsync(
        int userId, string? month, int categoryId, PlanAmountRequest request, string kind, CancellationToken ct)
    {
        var context = await StartAsync(userId, month, ct, forChange: true);
        if (context.Error is not null) return context.Error;

        var category = await categories.GetForUserAsync(categoryId, userId, ct);
        if (category is null)
            return ServiceResult<PlanDto>.NotFound(CategoryNotFoundMessage);

        var errors = new FieldErrors();
        if (category.Kind != kind)
            errors.Add("categoryId", kind == CategoryKinds.Expense
                ? $"\"{category.Name}\" is an income category. Only expense categories have a limit."
                : $"\"{category.Name}\" is an expense category. Only income categories have an expected income.");
        var amount = ValidateAmount(request.Amount, "amount", errors);
        if (errors.Any)
            return ServiceResult<PlanDto>.Invalid(errors.ToDictionary());

        var change = new { CategoryId = category.Id, Amount = amount };
        await plans.SaveAsync(userId, context.Month, plan => SetItem(plan, category.Id, amount),
            kind == CategoryKinds.Expense
                ? new { Month = Months.ToText(context.Month), Limit = change }
                : (object)new { Month = Months.ToText(context.Month), ExpectedIncome = change }, ct);

        return ServiceResult<PlanDto>.Ok(await BuildAsync(userId, context.Month, context.Currency!, ct));
    }

    public async Task<ServiceResult<PlanDto>> SetSavingsTargetAsync(
        int userId, string? month, PlanAmountRequest request, CancellationToken ct = default)
    {
        var context = await StartAsync(userId, month, ct, forChange: true);
        if (context.Error is not null) return context.Error;

        var errors = new FieldErrors();
        var target = ValidateAmount(request.Amount, "amount", errors);
        if (!errors.Any)
            await CheckTargetAsync(userId, context.Month, target, null, "amount", errors, ct);
        if (errors.Any)
            return ServiceResult<PlanDto>.Invalid(errors.ToDictionary());

        await plans.SaveAsync(userId, context.Month, plan => plan.SavingsTarget = target,
            new { Month = Months.ToText(context.Month), SavingsTarget = target }, ct);

        return ServiceResult<PlanDto>.Ok(await BuildAsync(userId, context.Month, context.Currency!, ct));
    }

    /// <summary>
    /// A savings target must not be above the expected income: the saved one, or <paramref name="newExpected"/> when the
    /// same request replaces the expected incomes.
    /// </summary>
    private async Task CheckTargetAsync(int userId, DateOnly month, decimal? target, Dictionary<int, decimal?>? newExpected,
        string field, FieldErrors errors, CancellationToken ct)
    {
        if (target is null) return;

        decimal expected;
        if (newExpected is not null)
            expected = newExpected.Values.Sum(v => v ?? 0);
        else
        {
            var incomeIds = await CategoryIdsAsync(userId, CategoryKinds.Income, ct);
            var plan = await plans.GetAsync(userId, month, ct);
            expected = plan?.Items.Where(i => incomeIds.Contains(i.CategoryId)).Sum(i => i.Amount ?? 0) ?? 0;
        }

        if (target > expected)
            errors.Add(field, $"The savings target ({Money.Format(target.Value)}) is higher than the expected income ({Money.Format(expected)}).");
    }

    public async Task<ServiceResult<PlanDto>> SaveAsync(int userId, string? month, SavePlanRequest request, CancellationToken ct = default)
    {
        var context = await StartAsync(userId, month, ct, forChange: true);
        if (context.Error is not null) return context.Error;

        var errors = new FieldErrors();
        var limits = await ValidateItemsAsync(userId, request.Limits, "limits", CategoryKinds.Expense, errors, ct);
        var expected = await ValidateItemsAsync(userId, request.ExpectedIncome, "expectedIncome", CategoryKinds.Income, errors, ct);
        var target = ValidateAmount(request.SavingsTarget, "savingsTarget", errors);
        if (!errors.Any)
            await CheckTargetAsync(userId, context.Month, target, expected, "savingsTarget", errors, ct);
        if (errors.Any)
            return ServiceResult<PlanDto>.Invalid(errors.ToDictionary());

        var expenseIds = await CategoryIdsAsync(userId, CategoryKinds.Expense, ct);
        var incomeIds = await CategoryIdsAsync(userId, CategoryKinds.Income, ct);
        await plans.SaveAsync(userId, context.Month, plan =>
            {
                if (limits is not null) ReplaceItems(plan, expenseIds, limits);
                if (expected is not null) ReplaceItems(plan, incomeIds, expected);
                if (target is not null) plan.SavingsTarget = target;
            },
            new
            {
                Month = Months.ToText(context.Month),
                Limits = limits?.Select(l => new { CategoryId = l.Key, Amount = l.Value }),
                ExpectedIncome = expected?.Select(l => new { CategoryId = l.Key, Amount = l.Value }),
                SavingsTarget = target,
            }, ct);

        return ServiceResult<PlanDto>.Ok(await BuildAsync(userId, context.Month, context.Currency!, ct));
    }

    /// <summary>Checks the month and that the user has a primary currency. A change to a closed month is refused.</summary>
    private async Task<(DateOnly Month, string? Currency, ServiceResult<PlanDto>? Error)> StartAsync(
        int userId, string? month, CancellationToken ct, bool forChange = false)
    {
        if (!Months.TryParse(month, out var firstDay))
            return (default, null, ServiceResult<PlanDto>.Invalid("month", Months.InvalidMessage(month)));

        if (forChange && months.IsClosed(firstDay))
            return (firstDay, null, ServiceResult<PlanDto>.Refused(ClosedMonthMessage(firstDay)));

        var currency = await users.GetPrimaryCurrencyAsync(userId, ct);
        if (currency is null)
            return (firstDay, null, ServiceResult<PlanDto>.Refused(UserSettingsService.NoPrimaryCurrencyMessage));

        return (firstDay, currency, null);
    }

    private async Task<PlanDto> BuildAsync(int userId, DateOnly month, string currency, CancellationToken ct)
    {
        var plan = await plans.GetAsync(userId, month, ct);
        var planned = plan?.Items.ToDictionary(i => i.CategoryId, i => i.Amount) ?? [];
        var all = await categories.GetByUserAsync(userId, null, ct);
        var expenseCategories = all.Where(c => c.Kind == CategoryKinds.Expense);
        var incomeCategories = all.Where(c => c.Kind == CategoryKinds.Income);

        // The plan is still shown when the spending cannot be converted; only "spent" is missing then.
        var figures = await statistics.GetMonthFiguresAsync(userId, month, ct);
        var f = figures.Value;

        var expenses = expenseCategories
            .Select(c => Expense(c, planned.GetValueOrDefault(c.Id), f?.SpentIn(c.Id)))
            .ToList();

        var income = incomeCategories
            .Select(c => Income(c, planned.GetValueOrDefault(c.Id), f?.ReceivedIn(c.Id)))
            .ToList();

        var expectedIncome = income.Sum(i => i.Expected ?? 0);
        var target = plan?.SavingsTarget;
        var available = expectedIncome - (target ?? 0);
        var plannedSpending = expenses.Sum(e => e.Planned ?? 0);

        // Without any expected income there is nothing to compare the limits with, so no warning.
        string? warning = null;
        if (income.Any(i => i.Expected is not null) && plannedSpending > available)
            warning = $"The planned spending is {Money.Format(plannedSpending - available)} {currency} above what is available " +
                      $"({Money.Format(available)} {currency}).";

        return new PlanDto(Months.ToText(month), currency, months.IsClosed(month), plan is not null, expenses, income, expectedIncome, target,
            available, plannedSpending, warning, f?.TotalExpenses, f?.TotalIncome, f?.TotalIncome - f?.TotalExpenses,
            f is null ? figures.Message : null, plan?.ConfirmedAt is not null);
    }

    private static PlanIncomeDto Income(Category c, decimal? expected, decimal? received)
    {
        decimal? difference = received - expected;
        return new PlanIncomeDto(c.Id, c.Name, c.Icon, expected, received, difference,
            difference is null ? null : Math.Max(-difference.Value, 0),
            difference is null ? null : Math.Max(difference.Value, 0));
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