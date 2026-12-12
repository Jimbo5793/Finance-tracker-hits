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
[Route("wallets")]
public class WalletsController(IWalletService service) : ControllerBase
{
    /// <summary>Wallets of the logged-in user, oldest first. Empty list if they have none.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<WalletDto>>> Get(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return Ok(await service.GetForUserAsync(userId.Value, ct));
    }

    /// <summary>
    /// The total balance of all the user's wallets in their primary currency, with today's rates (or the newest
    /// saved before today). No wallets: 0. 409 when no primary currency is chosen. When a wallet's currency has no
    /// rate, "total" is null and "notConverted" names those wallets (never a total that leaves a wallet out).
    /// </summary>
    [HttpGet("total")]
    [ProducesResponseType<WalletTotalDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WalletTotalDto>> GetTotal(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return this.ToActionResult(await service.GetTotalAsync(userId.Value, ct));
    }

    /// <summary>
    /// Renames a wallet and/or changes its currency, e.g. { "name": "Main card" }. A value that is not sent stays.
    /// 200 with the wallet (same balance and operations), 400 naming the field (a name the user already has, in any case),
    /// 404 for a wallet that is not the user's, 409 when the currency of a wallet with operations would change.
    /// </summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<WalletDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WalletDto>> Update(int id, [FromBody, ValidateNever] UpdateWalletRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return this.ToActionResult(await service.UpdateAsync(userId.Value, id, request, ct));
    }

    /// <summary>
    /// Deletes a wallet without operations (204); it is gone from the list and from the total. A wallet with operations
    /// (transfers it received count too): 409 with how many, and it stays. Another user's wallet: 404.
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
        return result.Status == ResultStatus.Ok ? NoContent() : this.ToActionResult(result);
    }

    /// <summary>
    /// Creates a wallet for the logged-in user. 201 with the new wallet,
    /// or 400 with an "errors" object naming each wrong field. Nothing is saved on 400.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<WalletDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<WalletDto>> Create(
        // All validation happens in WalletService, so every error names its field the same way.
        [FromBody, ValidateNever] CreateWalletRequest request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var result = await service.CreateAsync(userId.Value, request, ct);
        if (!result.Succeeded)
        {
            var modelState = new ModelStateDictionary();
            foreach (var (field, messages) in result.Errors)
                foreach (var message in messages)
                    modelState.AddModelError(field, message);
            return ValidationProblem(modelState);
        }

        return StatusCode(StatusCodes.Status201Created, result.Wallet);
    }
}
