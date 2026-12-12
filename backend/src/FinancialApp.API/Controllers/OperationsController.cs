using FinancialApp.API.Auth;
using FinancialApp.BLL.Models;
using FinancialApp.BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace FinancialApp.API.Controllers;

[ApiController]
[Authorize]
[Route("operations")]
public class OperationsController(IOperationService service) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<OperationDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<OperationDto>>> Get(
        [FromQuery] string? walletId,
        [FromQuery] string? type,
        [FromQuery] string? limit,
        [FromQuery] string? offset,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var result = await service.GetAsync(userId.Value, walletId, type, limit, offset, ct);

        switch (result.Outcome)
        {
            case GetOperationsOutcome.Ok:
                return Ok(result.Operations);

            case GetOperationsOutcome.Invalid:
            {
                var modelState = new ModelStateDictionary();
                foreach (var (field, messages) in result.Errors!)
                foreach (var message in messages)
                    modelState.AddModelError(field, message);
                return ValidationProblem(modelState);
            }

            default:
                return NotFound(new { title = "Wallet not found." });
        }
    }
    
    /// Records an income or an expense in one of the logged-in user's wallets. 201 with the new operation,
    /// 400 with an "errors" object naming each wrong field, or 404 if the wallet is not the user's.
    /// Nothing is saved on 400 or 404.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<OperationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OperationDto>> Create(
        // All validation happens in OperationService, so every error names its field the same way.
        [FromBody, ValidateNever] CreateOperationRequest request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var result = await service.CreateAsync(userId.Value, request, ct);

        switch (result.Outcome)
        {
            case CreateOperationOutcome.Created:
                return StatusCode(StatusCodes.Status201Created, result.Operation);

            case CreateOperationOutcome.Invalid:
            {
                var modelState = new ModelStateDictionary();
                foreach (var (field, messages) in result.Errors!)
                    foreach (var message in messages)
                        modelState.AddModelError(field, message);
                return ValidationProblem(modelState);
            }

            default:
                return NotFound(new { title = "Wallet not found." });
        }
    }
    
    /// <summary>One operation of the logged-in user, or 404 "Operation not found."</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<OperationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OperationDto>> GetById(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var operation = await service.GetByIdAsync(userId.Value, id, ct);
        return operation is null ? NotFound(new { title = "Operation not found." }) : Ok(operation);
    }

    /// <summary>
    /// Changes an income or expense of the current month. The body is the same as for POST; a missing type or
    /// date keeps the operation's own value. 200 with the changed operation, 400 naming each wrong field,
    /// 404 if the operation (or the new wallet) is not the user's, 409 for a transfer or an operation of a closed
    /// (previous) month. A new date in a closed month is a 400 on "date" saying the month is closed.
    /// Nothing is changed unless the answer is 200.
    /// </summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<OperationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OperationDto>> Update(
        int id,
        // All validation happens in OperationService, so every error names its field the same way.
        [FromBody, ValidateNever] CreateOperationRequest request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var result = await service.UpdateAsync(userId.Value, id, request, ct);

        switch (result.Outcome)
        {
            case UpdateOperationOutcome.Updated:
                return Ok(result.Operation);

            case UpdateOperationOutcome.Invalid:
            {
                var modelState = new ModelStateDictionary();
                foreach (var (field, messages) in result.Errors!)
                foreach (var message in messages)
                    modelState.AddModelError(field, message);
                return ValidationProblem(modelState);
            }

            case UpdateOperationOutcome.NotEditable:
                return Conflict(new { title = result.Message });

            case UpdateOperationOutcome.WalletNotFound:
                return NotFound(new { title = "Wallet not found." });

            default:
                return NotFound(new { title = "Operation not found." });
        }
    }

    /// <summary>
    /// Deletes an income, expense or transfer of the current month. 204 when deleted, 404 if the operation
    /// is not the user's, 409 for an operation of a previous month (then it stays).
    /// </summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var result = await service.DeleteAsync(userId.Value, id, ct);

        return result.Outcome switch
        {
            DeleteOperationOutcome.Deleted => NoContent(),
            DeleteOperationOutcome.NotDeletable => Conflict(new { title = result.Message }),
            _ => NotFound(new { title = "Operation not found." }),
        };
    }

    [HttpPost("transfers")]
    [ProducesResponseType<OperationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OperationDto>> CreateTransfer(
        // All validation happens in OperationService, so every error names its field the same way.
        [FromBody, ValidateNever] CreateTransferRequest request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var result = await service.CreateTransferAsync(userId.Value, request, ct);

        switch (result.Outcome)
        {
            case CreateOperationOutcome.Created:
                return StatusCode(StatusCodes.Status201Created, result.Operation);

            case CreateOperationOutcome.Invalid:
            {
                var modelState = new ModelStateDictionary();
                foreach (var (field, messages) in result.Errors!)
                foreach (var message in messages)
                    modelState.AddModelError(field, message);
                return ValidationProblem(modelState);
            }

            default:
                return NotFound(new { title = "Wallet not found." });
        }
    }
}
