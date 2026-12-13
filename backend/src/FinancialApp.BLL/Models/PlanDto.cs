namespace FinancialApp.BLL.Models;

/// <summary>
/// The plan of a month against what was spent, in the primary currency. Every expense category of the user is listed;
/// <see cref="PlanExpenseDto.Planned"/> is null when no limit is set (which is not the same as 0).
/// <see cref="HasPlan"/> is false when the month has no plan yet. <see cref="Closed"/> is true for a month before the current one. Incomes and transfers are never in "spent".
/// Every income category is listed in <see cref="Income"/> with its expected income (null when not set), and
/// <see cref="ExpectedIncome"/> is the total of the expected incomes that are set.
/// <see cref="SavingsTarget"/> is null when not set; <see cref="AvailableToSpend"/> is the expected income minus the target.
/// <see cref="PlannedSpending"/> is the total of the limits that are set. When an expected income is set and the planned
/// spending is above <see cref="AvailableToSpend"/>, <see cref="Warning"/> says by how much (the plan is still saved).
/// <see cref="Spent"/> and <see cref="Received"/> are all expenses and incomes of the month (also without a category);
/// transfers are never counted. <see cref="Result"/> is received minus spent.
/// When the operations cannot be converted (no rate), the actual amounts are null and <see cref="Notice"/> says why.
/// </summary>
public record PlanDto(
    string Month,
    string Currency,
    bool Closed,
    bool HasPlan,
    IReadOnlyList<PlanExpenseDto> Expenses,
    IReadOnlyList<PlanIncomeDto> Income,
    decimal ExpectedIncome,
    decimal? SavingsTarget,
    decimal AvailableToSpend,
    decimal PlannedSpending,
    string? Warning,
    decimal? Spent,
    decimal? Received,
    decimal? Result,
    string? Notice,
    bool Confirmed = false);
    
/// <summary>One month that has a plan, for the list of plans. The amounts are in <paramref name="Currency"/>: the primary currency, or the one the plan is saved in when there is no rate to convert it.</summary>
public record PlanListItemDto(string Month, decimal PlannedSpending, decimal ExpectedIncome, decimal? SavingsTarget, string Currency);

/// <param name="Difference">Received minus expected: below 0 when less came in than expected. Null without an expected income.</param>
/// <param name="LessThanExpected">How much less than expected came in (0 when at least the expected income). Null without one.</param>
/// <param name="MoreThanExpected">How much more than expected came in (0 when not more). Null without an expected income.</param>
public record PlanIncomeDto(
    int CategoryId, string Name, string Icon, decimal? Expected, decimal? Received,
    decimal? Difference, decimal? LessThanExpected, decimal? MoreThanExpected);

/// <param name="Difference">Planned minus spent: what is left, or below 0 how much is over the plan. Null without a limit.</param>
/// <param name="Left">What can still be spent (0 when over the plan). Null without a limit.</param>
/// <param name="Over">How much is spent above the limit (0 when within it). Null without a limit.</param>
public record PlanExpenseDto(
    int CategoryId, string Name, string Icon, decimal? Planned, decimal? Spent, decimal? Difference, decimal? Left, decimal? Over);
