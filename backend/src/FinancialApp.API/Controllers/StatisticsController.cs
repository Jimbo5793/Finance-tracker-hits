using FinancialApp.API.Auth;
using FinancialApp.BLL.Models;
using FinancialApp.BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinancialApp.API.Controllers;

[ApiController]
[Authorize]
[Route("statistics")]
public class StatisticsController(IStatisticsService service, TimeProvider time) : ControllerBase
{
    /// <summary>
    /// The expenses of a month (?month=yyyy-MM, default: the current month) by category and subcategory, with the
    /// total, in the primary currency. No expenses: an empty list and 0. A wrong month: 400 naming "month".
    /// 409 when no primary currency is chosen, or an expense's currency has no rate.
    /// </summary>
    [HttpGet("spending")]
    [ProducesResponseType<MonthSpendingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MonthSpendingDto>> GetSpending([FromQuery] string? month, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        if (!TryGetMonth(month, out var firstDay))
            return this.ToActionResult(ServiceResult<MonthSpendingDto>.Invalid("month", Months.InvalidMessage(month)));

        return this.ToActionResult(await service.GetSpendingAsync(userId.Value, firstDay, ct));
    }

    /// <summary>
    /// Income, expenses and the result (income minus expenses) of a month (?month=yyyy-MM, default: the current month),
    /// in the primary currency. Transfers are in neither. No operations: all 0. A wrong month: 400 naming "month".
    /// </summary>
    [HttpGet("summary")]
    [ProducesResponseType<MonthSummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MonthSummaryDto>> GetSummary([FromQuery] string? month, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        if (!TryGetMonth(month, out var firstDay))
            return this.ToActionResult(ServiceResult<MonthSummaryDto>.Invalid("month", Months.InvalidMessage(month)));

        return this.ToActionResult(await service.GetSummaryAsync(userId.Value, firstDay, ct));
    }

    private bool TryGetMonth(string? value, out DateOnly firstDay)
    {
        if (value is null)
        {
            firstDay = Months.FirstDay(DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime));
            return true;
        }
        return Months.TryParse(value, out firstDay);
    }
}
