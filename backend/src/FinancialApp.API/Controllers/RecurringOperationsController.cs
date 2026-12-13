using FinancialApp.API.Auth;
using FinancialApp.BLL.Models;
using FinancialApp.BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace FinancialApp.API.Controllers;

[ApiController]
[Authorize]
[Route("recurring-operations")]
public class RecurringOperationsController(IRecurringOperationService service) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<RecurringOperationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Create(
        [FromBody, ValidateNever] CreateRecurringOperationRequest request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var result = await service.CreateAsync(userId.Value, request, ct);
        return result.Status == ResultStatus.Ok
            ? StatusCode(StatusCodes.Status201Created, result.Value)
            : this.ToActionResult(result);
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<RecurringOperationDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RecurringOperationDto>>> GetAll(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return Ok(await service.GetAllAsync(userId.Value, ct));
    }

    [HttpPut("{id:int}/active")]
    [ProducesResponseType<RecurringOperationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> SetActive(
        int id, [FromBody, ValidateNever] SetRecurringActiveRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return this.ToActionResult(await service.SetActiveAsync(userId.Value, id, request, ct));
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return await service.DeleteAsync(userId.Value, id, ct)
            ? NoContent()
            : NotFound(new { title = RecurringOperationService.NotFoundMessage });
    }
}