using FinancialApp.API.Auth;
using FinancialApp.BLL.Models;
using FinancialApp.BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace FinancialApp.API.Controllers;

/// <summary>
/// Plans per month ("yyyy-MM"), in the primary currency. A wrong month is a 400 naming "month";
/// 409 when the user has no primary currency, and for any change to the plan of a closed month.
/// </summary>
[ApiController]
[Authorize]
[Route("plans")]
public class PlansController(IPlanService service) : ControllerBase
{
    /// <summary>Every month that has a plan, newest first, with its planned spending, expected income and savings target.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PlanListItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlanListItemDto>>> GetAll(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return Ok(await service.GetAllAsync(userId.Value, ct));
    }
    
    /// <summary>The plan of the current month. Without a plan the answer is 200 with "hasPlan": false. 409 without a primary currency.</summary>
    [HttpGet("current")]
    [ProducesResponseType<PlanDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlanDto>> GetCurrent(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return this.ToActionResult(await service.GetCurrentAsync(userId.Value, ct));
    }

    /// <summary>Creates the empty plan of the current month. If it exists, the existing plan is the answer (no second plan).</summary>
    [HttpPost]
    [ProducesResponseType<PlanDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlanDto>> Create(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return this.ToActionResult(await service.CreateCurrentAsync(userId.Value, ct));
    }

    /// <summary>Confirms the plan of a month ("confirmed": true). A month without a plan gets an empty confirmed one. 409 for a closed month.</summary>
    [HttpPost("{month}/confirm")]
    [ProducesResponseType<PlanDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlanDto>> Confirm(string month, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return this.ToActionResult(await service.ConfirmAsync(userId.Value, month, ct));
    }

    /// <summary>
    /// The plan of a month with the spending and the result (income minus expenses). A month without a plan answers
    /// "hasPlan": false and no planned amounts, but still the spending and the result.
    /// </summary>
    [HttpGet("{month}")]
    [ProducesResponseType<PlanDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlanDto>> Get(string month, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return this.ToActionResult(await service.GetAsync(userId.Value, month, ct));
    }

    /// <summary>
    /// Saves the whole plan of a month (also without any limit), e.g. { "limits": [{ "categoryId": 1, "amount": 10000 }],
    /// "expectedIncome": [{ "categoryId": 2, "amount": 50000 }] }.
    /// A list that is sent replaces that part of the plan. 200 with the plan, 400 naming each wrong field.
    /// </summary>
    [HttpPut("{month}")]
    [ProducesResponseType<PlanDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlanDto>> Save(string month, [FromBody, ValidateNever] SavePlanRequest? request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return this.ToActionResult(await service.SaveAsync(userId.Value, month, request ?? new SavePlanRequest(null), ct));
    }

    /// <summary>
    /// Sets the expected income of one income category, { "amount": 50000 } (null clears it).
    /// 200 with the plan, 400 naming "amount", or "categoryId" for an expense category; 404 for a category that is not the user's.
    /// </summary>
    [HttpPut("{month}/expected-income/{categoryId:int}")]
    [ProducesResponseType<PlanDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlanDto>> SetExpectedIncome(
        string month, int categoryId, [FromBody, ValidateNever] PlanAmountRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return this.ToActionResult(await service.SetExpectedIncomeAsync(userId.Value, month, categoryId, request, ct));
    }

    /// <summary>
    /// Sets the savings target, { "amount": 10000 } (null clears it). "availableToSpend" in the plan is the expected
    /// income minus the target. A target above the expected income: 400 naming "amount", and it is not saved.
    /// </summary>
    [HttpPut("{month}/savings-target")]
    [ProducesResponseType<PlanDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlanDto>> SetSavingsTarget(
        string month, [FromBody, ValidateNever] PlanAmountRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return this.ToActionResult(await service.SetSavingsTargetAsync(userId.Value, month, request, ct));
    }

    /// <summary>
    /// Sets the limit of one expense category, { "amount": 10000 } (null clears it; 0 is a limit of 0).
    /// 200 with the plan, 400 naming "amount" or "categoryId", 404 for a category that is not the user's.
    /// </summary>
    [HttpPut("{month}/limits/{categoryId:int}")]
    [ProducesResponseType<PlanDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlanDto>> SetLimit(
        string month, int categoryId, [FromBody, ValidateNever] PlanAmountRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return this.ToActionResult(await service.SetLimitAsync(userId.Value, month, categoryId, request, ct));
    }
}
