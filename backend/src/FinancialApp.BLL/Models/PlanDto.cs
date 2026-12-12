namespace FinancialApp.BLL.Models;

/// <summary>
/// The plan of a month, in the primary currency. Every expense category of the user is listed;
/// <see cref="PlanExpenseDto.Planned"/> is null when no limit is set (which is not the same as 0).
/// <see cref="HasPlan"/> is false when the month has no plan yet.
/// </summary>
public record PlanDto(string Month, string Currency, bool HasPlan, IReadOnlyList<PlanExpenseDto> Expenses);

public record PlanExpenseDto(int CategoryId, string Name, string Icon, decimal? Planned);
