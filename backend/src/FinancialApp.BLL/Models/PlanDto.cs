namespace FinancialApp.BLL.Models;

/// <summary>
/// The plan of a month against what was spent, in the primary currency. Every expense category of the user is listed;
/// <see cref="PlanExpenseDto.Planned"/> is null when no limit is set (which is not the same as 0).
/// <see cref="HasPlan"/> is false when the month has no plan yet. Incomes and transfers are never in "spent".
/// When the spending cannot be converted (no rate), "spent" is null and <see cref="Notice"/> says why.
/// </summary>
public record PlanDto(string Month, string Currency, bool HasPlan, IReadOnlyList<PlanExpenseDto> Expenses, string? Notice);

/// <param name="Difference">Planned minus spent: what is left, or below 0 how much is over the plan. Null without a limit.</param>
/// <param name="Left">What can still be spent (0 when over the plan). Null without a limit.</param>
/// <param name="Over">How much is spent above the limit (0 when within it). Null without a limit.</param>
public record PlanExpenseDto(
    int CategoryId, string Name, string Icon, decimal? Planned, decimal? Spent, decimal? Difference, decimal? Left, decimal? Over);
