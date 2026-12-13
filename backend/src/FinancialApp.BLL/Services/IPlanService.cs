using FinancialApp.BLL.Models;

namespace FinancialApp.BLL.Services;

/// <summary>
/// Plans of a month. The month is "yyyy-MM"; a wrong month is an error on "month". Every call is refused (409) when the
/// user has no primary currency, because the planned amounts are in that currency. A change to the plan of a closed month
/// (before the current month, see <see cref="IMonthRule"/>) is refused with the reason, and nothing changes.
/// </summary>
public interface IPlanService
{
    /// <summary>Every month that has a plan, newest first. Only the user's own plans.</summary>
    Task<IReadOnlyList<PlanListItemDto>> GetAllAsync(int userId, CancellationToken ct = default);
    
    Task<ServiceResult<PlanDto>> GetCurrentAsync(int userId, CancellationToken ct = default);
    Task<ServiceResult<PlanDto>> CreateCurrentAsync(int userId, CancellationToken ct = default);
    Task<ServiceResult<PlanDto>> ConfirmAsync(int userId, string? month, CancellationToken ct = default);

    Task<ServiceResult<PlanDto>> GetAsync(int userId, string? month, CancellationToken ct = default);

    /// <summary>Sets (or with null clears) the limit of one expense category. Another user's category: not found.</summary>
    Task<ServiceResult<PlanDto>> SetLimitAsync(int userId, string? month, int categoryId, PlanAmountRequest request, CancellationToken ct = default);

    /// <summary>Sets (or with null clears) the expected income of one income category. Another user's category: not found.</summary>
    Task<ServiceResult<PlanDto>> SetExpectedIncomeAsync(int userId, string? month, int categoryId, PlanAmountRequest request, CancellationToken ct = default);

    /// <summary>
    /// Sets (or with null clears) the savings target. A target above the expected income is an error on "amount" and
    /// is not saved; exactly the expected income is fine and leaves 0 to spend.
    /// </summary>
    Task<ServiceResult<PlanDto>> SetSavingsTargetAsync(int userId, string? month, PlanAmountRequest request, CancellationToken ct = default);

    /// <summary>Saves the whole plan, also one without any limit.</summary>
    Task<ServiceResult<PlanDto>> SaveAsync(int userId, string? month, SavePlanRequest request, CancellationToken ct = default);
}
