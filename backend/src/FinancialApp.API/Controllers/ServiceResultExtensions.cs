using FinancialApp.BLL.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FinancialApp.API.Controllers;

public static class ServiceResultExtensions
{
    /// <summary>200 with the value, 400 with an "errors" object naming each wrong field, 404 or 409 with a title.</summary>
    public static ActionResult ToActionResult<T>(this ControllerBase controller, ServiceResult<T> result) =>
        result.Status switch
        {
            ResultStatus.Ok => controller.Ok(result.Value),
            ResultStatus.Invalid => controller.ValidationProblem(ToModelState(result.Errors!)),
            ResultStatus.NotFound => controller.NotFound(new { title = result.Message }),
            _ => controller.Conflict(new { title = result.Message }),
        };

    private static ModelStateDictionary ToModelState(IReadOnlyDictionary<string, string[]> errors)
    {
        var modelState = new ModelStateDictionary();
        foreach (var (field, messages) in errors)
            foreach (var message in messages)
                modelState.AddModelError(field, message);
        return modelState;
    }
}
