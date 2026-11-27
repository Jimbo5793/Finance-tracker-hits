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

    private static ModelStateDictionary ToModelState(IReadOnlyDictionary<string, string[]> errors)
    {
        var modelState = new ModelStateDictionary();
        foreach (var (field, messages) in errors)
        foreach (var message in messages)
            modelState.AddModelError(field, message);
        return modelState;
    }
}