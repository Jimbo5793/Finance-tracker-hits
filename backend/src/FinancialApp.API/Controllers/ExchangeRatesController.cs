using FinancialApp.BLL.Models;
using FinancialApp.BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FinancialApp.API.Controllers;

[ApiController]
[Authorize]
[Route("exchange-rates")]
public class ExchangeRatesController(IExchangeRateService service) : ControllerBase
{
    [HttpGet("convert")]
    [ProducesResponseType<ConversionPreviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ConversionPreviewDto>> ConvertPreview(
        [FromQuery(Name = "from")] string? fromCurrency,
        [FromQuery(Name = "to")] string? toCurrency,
        [FromQuery] string? amount,
        CancellationToken ct)
    {
        var result = await service.PreviewAsync(fromCurrency, toCurrency, amount, ct);
        if (!result.Succeeded)
            return ValidationProblem(ToModelState(result.Errors));

        return Ok(result.Preview);
    }

    /// <summary>
    /// The daily rates of a currency pair, newest first: ?from=EUR&amp;to=RUB&amp;start=2026-12-01&amp;end=2026-12-05
    /// (default: the 30 days up to today). A day without a rate for both currencies is left out; pairs without a direct
    /// rate are calculated like the conversion preview. from equal to to, or a currency not in the list: 400 naming the field.
    /// No rates in the range: an empty list. Start after end: 400 naming "start". More than 366 days: 400 naming "end".
    /// </summary>
    [HttpGet("history")]
    [ProducesResponseType<RateHistoryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RateHistoryDto>> History(
        [FromQuery] string? from, [FromQuery] string? to, [FromQuery] string? start, [FromQuery] string? end, CancellationToken ct) =>
        this.ToActionResult(await service.GetHistoryAsync(from, to, start, end, ct));

    private static ModelStateDictionary ToModelState(IReadOnlyDictionary<string, string[]> errors)
    {
        var modelState = new ModelStateDictionary();
        foreach (var (field, messages) in errors)
        foreach (var message in messages)
            modelState.AddModelError(field, message);
        return modelState;
    }
}