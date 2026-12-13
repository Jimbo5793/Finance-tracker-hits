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

    public static string EmailBody(string code) =>
        $"""
        Hello,

        Your recovery code for Finance Tracker is: {code}

        The code is valid for {CodeLifetime.TotalMinutes:0} minutes. If you did not ask to reset your password, you can ignore this email.
        """;
}