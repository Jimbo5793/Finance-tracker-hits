using FinancialApp.API.Auth;
using FinancialApp.BLL.Models;
using FinancialApp.BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace FinancialApp.API.Controllers;

[ApiController]
[Route("auth")]
public class AuthController(IAuthService auth, ISignupService signup, IPasswordResetService passwordReset) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Login(
        [FromBody, ValidateNever] LoginRequest request, CancellationToken ct)
    {
        var result = await auth.LoginAsync(request, ct);

        switch (result.Outcome)
        {
            case LoginOutcome.Success:
                return Ok(result.Response);

            case LoginOutcome.Invalid:
            {
                var modelState = new ModelStateDictionary();
                foreach (var (field, messages) in result.Errors!)
                foreach (var message in messages)
                    modelState.AddModelError(field, message);
                return ValidationProblem(modelState);
            }

            default:
                return StatusCode(StatusCodes.Status401Unauthorized, new { title = "Invalid username or password." });
        }
    }
    
    [HttpPost("signup")]
    [AllowAnonymous]
    [ProducesResponseType<SignupResponse>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<SignupResponse>> Signup(
        [FromBody, ValidateNever] SignupRequest request, CancellationToken ct)
    {
        var result = await signup.SignupAsync(request, ct);

        switch (result.Outcome)
        {
            case SignupOutcome.Pending:
                return StatusCode(StatusCodes.Status202Accepted, result.Response);

            case SignupOutcome.Invalid:
            {
                var modelState = new ModelStateDictionary();
                foreach (var (field, messages) in result.Errors!)
                foreach (var message in messages)
                    modelState.AddModelError(field, message);
                return ValidationProblem(modelState);
            }

            default:
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    new { title = "Could not send the email. Try again." });
        }
    }
    
    [HttpPost("verify")]
    [AllowAnonymous]
    [ProducesResponseType<VerifiedUserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public async Task<ActionResult<VerifiedUserDto>> Verify(
        [FromBody, ValidateNever] VerifySignupRequest request, CancellationToken ct)
    {
        var result = await signup.VerifyAsync(request, ct);

        switch (result.Outcome)
        {
            case VerifyOutcome.Created:
                return StatusCode(StatusCodes.Status201Created, result.User);

            case VerifyOutcome.Invalid or VerifyOutcome.WrongCode:
            {
                var modelState = new ModelStateDictionary();
                foreach (var (field, messages) in result.Errors!)
                foreach (var message in messages)
                    modelState.AddModelError(field, message);
                var problem = ProblemDetailsFactory.CreateValidationProblemDetails(HttpContext, modelState);
                if (result.TriesLeft is not null)
                    problem.Extensions["triesLeft"] = result.TriesLeft;
                return BadRequest(problem);
            }

            case VerifyOutcome.Expired:
                return StatusCode(StatusCodes.Status410Gone, new { title = "The code has expired. Sign up again." });

            default:
                return NotFound(new { title = "Sign up again." });
        }
    }
    
    [HttpPost("password-reset")]
    [AllowAnonymous]
    [ProducesResponseType<PasswordResetResponse>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<PasswordResetResponse>> RequestPasswordReset(
        [FromBody, ValidateNever] PasswordResetRequest request, CancellationToken ct)
    {
        var result = await passwordReset.RequestAsync(request, ct);

        switch (result.Outcome)
        {
            case PasswordResetOutcome.Sent:
                return StatusCode(StatusCodes.Status202Accepted, result.Response);

            case PasswordResetOutcome.Invalid:
            {
                var modelState = new ModelStateDictionary();
                foreach (var (field, messages) in result.Errors!)
                foreach (var message in messages)
                    modelState.AddModelError(field, message);
                return ValidationProblem(modelState);
            }

            case PasswordResetOutcome.NotRegistered:
                return NotFound(new { title = PasswordResetService.NotRegisteredMessage });

            default:
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    new { title = "Could not send the email. Try again." });
        }
    }
    
    [HttpPost("password-reset/confirm")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public async Task<IActionResult> ConfirmPasswordReset(
        [FromBody, ValidateNever] ConfirmPasswordResetRequest request, CancellationToken ct)
    {
        var result = await passwordReset.ConfirmAsync(request, ct);

        switch (result.Outcome)
        {
            case ConfirmResetOutcome.CodeAccepted or ConfirmResetOutcome.PasswordChanged:
                return Ok(new { message = result.Message });

            case ConfirmResetOutcome.Invalid or ConfirmResetOutcome.WrongCode:
            {
                var modelState = new ModelStateDictionary();
                foreach (var (field, messages) in result.Errors!)
                foreach (var message in messages)
                    modelState.AddModelError(field, message);
                var problem = ProblemDetailsFactory.CreateValidationProblemDetails(HttpContext, modelState);
                if (result.TriesLeft is not null)
                    problem.Extensions["triesLeft"] = result.TriesLeft;
                return BadRequest(problem);
            }

            case ConfirmResetOutcome.Expired:
                return StatusCode(StatusCodes.Status410Gone, new { title = "Entered recovery code was expired." });

            case ConfirmResetOutcome.AlreadyUsed:
                return StatusCode(StatusCodes.Status410Gone, new { title = "Entered recovery code was already used." });

            default:
                return NotFound(new { title = "Request a new code." });
        }
    }

    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var jti = User.GetTokenId();
        if (jti is null) return Unauthorized();

        await auth.LogoutAsync(jti.Value, ct);
        return NoContent();
    }
}