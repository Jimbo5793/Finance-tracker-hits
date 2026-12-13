using FinancialApp.API.Auth;
using FinancialApp.BLL.Models;
using FinancialApp.BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace FinancialApp.API.Controllers;

[ApiController]
[Authorize]
[Route("users/me")]
public class UsersController(IUserSettingsService settings) : ControllerBase
{
    /// <summary>The primary currency of the logged-in user. null until they choose one.</summary>
    [HttpGet("primary-currency")]
    [ProducesResponseType<PrimaryCurrencyDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PrimaryCurrencyDto>> GetPrimaryCurrency(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return Ok(await settings.GetPrimaryCurrencyAsync(userId.Value, ct));
    }

    /// <summary>
    /// Sets the primary currency, e.g. { "primaryCurrency": "RUB" }. 200 with the saved value, or 400 naming
    /// "primaryCurrency" for an empty code or one that is not in the currency list (then nothing changes).
    /// Operations and wallet balances keep their own currencies.
    /// </summary>
    [HttpPut("primary-currency")]
    [ProducesResponseType<PrimaryCurrencyDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PrimaryCurrencyDto>> SetPrimaryCurrency(
        [FromBody, ValidateNever] PrimaryCurrencyDto request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return this.ToActionResult(await settings.SetPrimaryCurrencyAsync(userId.Value, request.PrimaryCurrency, ct));
    }
    [HttpGet]
    [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserProfileDto>> GetProfile(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var profile = await settings.GetProfileAsync(userId.Value, ct);
        return profile is null ? NotFound() : Ok(profile);
    }
}
