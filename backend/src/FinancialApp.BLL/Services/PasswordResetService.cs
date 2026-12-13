using System.Security.Cryptography;
using FinancialApp.BLL.Models;
using FinancialApp.DAL.Repositories;
using FinancialApp.DB.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace FinancialApp.BLL.Services;

public class PasswordResetService(
    IUserRepository users,
    IPasswordResetCodeRepository codes,
    IPasswordHasher<User> hasher,
    IEmailSender email,
    TimeProvider time,
    ILogger<PasswordResetService> logger) : IPasswordResetService
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);

    public const string EmailSubject = "Your Finance Tracker password reset code";
    public const string NotRegisteredMessage = "Cannot find account associated with this email.";

    public async Task<PasswordResetResult> RequestAsync(PasswordResetRequest request, CancellationToken ct = default)
    {
        var errors = new Dictionary<string, string[]>();
        var address = SignupService.ValidateEmail(request.Email, errors);
        if (address is null)
            return PasswordResetResult.Invalid(errors);

        // The address has an @, so this looks the user up by email (ignoring case).
        var user = await users.FindByLoginAsync(address, ct);
        if (user is null)
            return PasswordResetResult.NotRegistered();

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var expiresAt = time.GetUtcNow().UtcDateTime.Add(CodeLifetime);

        try
        {
            await email.SendAsync(user.Email, EmailSubject, EmailBody(code), ct);
        }
        catch (EmailSendException ex)
        {
            // Never log the code or the address.
            logger.LogWarning("Could not send the password reset email: {Error}", ex.Message);
            return PasswordResetResult.EmailFailed();
        }

        await codes.SaveAsync(new PasswordResetCode
        {
            Email = user.Email,
            CodeHash = hasher.HashPassword(user, code),
            ExpiresAt = expiresAt,
        }, ct);

        logger.LogInformation("Password reset code sent; it expires at {ExpiresAt:u}.", expiresAt);
        return PasswordResetResult.Sent(new PasswordResetResponse(
            $"We sent a 6-digit recovery code to {user.Email}. It is valid for {CodeLifetime.TotalMinutes:0} minutes.",
            user.Email, expiresAt));
    }
    
        public const string InvalidCodeMessage = "Invalid recovery code.";

    public async Task<ConfirmPasswordResetResult> ConfirmAsync(
        ConfirmPasswordResetRequest request, CancellationToken ct = default)
    {
        var errors = new Dictionary<string, string[]>();
        var address = request.Email?.Trim();
        if (string.IsNullOrEmpty(address))
            errors["email"] = ["Email is required."];
        var code = request.Code?.Trim();
        if (string.IsNullOrEmpty(code))
            errors["code"] = ["Code is required."];
        else if (code.Length != 6 || !code.All(char.IsAsciiDigit))
            errors["code"] = ["The code has 6 digits."];
        if (errors.Count > 0)
            return ConfirmPasswordResetResult.Invalid(errors);

        var saved = await codes.FindByEmailAsync(address!, ct);
        if (saved is null || saved.FailedAttempts >= PasswordResetCode.MaxFailedAttempts)
            return ConfirmPasswordResetResult.NoRequest();

        if (saved.UsedAt is not null)
            return ConfirmPasswordResetResult.AlreadyUsed();

        if (saved.ExpiresAt <= time.GetUtcNow().UtcDateTime)
            return ConfirmPasswordResetResult.Expired();

        if (hasher.VerifyHashedPassword(new User(), saved.CodeHash, code!) == PasswordVerificationResult.Failed)
        {
            var failed = await codes.AddFailedAttemptAsync(saved.Id, ct);
            var left = Math.Max(0, PasswordResetCode.MaxFailedAttempts - failed);
            logger.LogInformation("Wrong recovery code; {TriesLeft} tries left.", left);
            if (left > 0)
                return ConfirmPasswordResetResult.WrongCode(left,
                    $"{InvalidCodeMessage} {left} {(left == 1 ? "try" : "tries")} left.");

            await codes.DeleteAsync(saved.Id, ct);
            return ConfirmPasswordResetResult.WrongCode(0, $"{InvalidCodeMessage} No tries left. Request a new code.");
        }

        if (request.NewPassword is null)
            return ConfirmPasswordResetResult.CodeAccepted();

        SignupService.ValidatePassword(request.NewPassword, errors, "newPassword");
        if (errors.Count > 0)
            return ConfirmPasswordResetResult.Invalid(errors);

        var user = await users.FindByLoginAsync(saved.Email, ct);
        if (user is null)
            return ConfirmPasswordResetResult.NoRequest();

        var done = await codes.CompleteAsync(saved, hasher.HashPassword(user, request.NewPassword),
            time.GetUtcNow().UtcDateTime, ct);
        if (!done)
            return ConfirmPasswordResetResult.AlreadyUsed();

        logger.LogInformation("Password reset for user {UserId}.", user.Id);
        return ConfirmPasswordResetResult.PasswordChanged();
    }

    public static string EmailBody(string code) =>
        $"""
        Hello,

        Your recovery code for Finance Tracker is: {code}

        The code is valid for {CodeLifetime.TotalMinutes:0} minutes. If you did not ask to reset your password, you can ignore this email.
        """;
}