using System.Net.Mail;
using System.Security.Cryptography;
using FinancialApp.BLL.Models;
using FinancialApp.DAL.Repositories;
using FinancialApp.DB.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace FinancialApp.BLL.Services;

public class SignupService(
    IUserRepository users,
    IPendingSignupRepository pending,
    IPasswordHasher<User> hasher,
    IEmailSender email,
    TimeProvider time,
    ILogger<SignupService> logger) : ISignupService
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
    public const int MaxEmailLength = 255;
    public const int MinUsernameLength = 3;
    public const int MaxUsernameLength = 30;
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 128;

    public const string EmailSubject = "Your Finance Tracker verification code";

    public async Task<SignupResult> SignupAsync(SignupRequest request, CancellationToken ct = default)
    {
        var errors = new Dictionary<string, string[]>();
        var address = ValidateEmail(request.Email, errors);
        var username = ValidateUsername(request.Username, errors);
        ValidatePassword(request.Password, errors);

        // Names and emails are compared ignoring case, like the citext columns.
        if (address is not null && await users.EmailExistsAsync(address, ct))
            errors["email"] = ["An account with this email already exists."];
        if (username is not null && await users.UsernameExistsAsync(username, ct))
            errors["username"] = ["This username is already taken."];

        if (errors.Count > 0)
            return SignupResult.Invalid(errors);

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var expiresAt = time.GetUtcNow().UtcDateTime.Add(CodeLifetime);

        try
        {
            await email.SendAsync(address!, EmailSubject, EmailBody(code), ct);
        }
        catch (EmailSendException ex)
        {
            // Never log the code or the address.
            logger.LogWarning("Could not send the verification email: {Error}", ex.Message);
            return SignupResult.EmailFailed();
        }

        await pending.SaveAsync(new PendingSignup
        {
            Email = address!,
            Username = username!,
            PasswordHash = hasher.HashPassword(new User { Email = address! }, request.Password!),
            CodeHash = hasher.HashPassword(new User { Email = address! }, code),
            ExpiresAt = expiresAt,
        }, ct);

        logger.LogInformation("Verification code sent; the pending sign-up expires at {ExpiresAt:u}.", expiresAt);
        return SignupResult.Pending(new SignupResponse(
            $"We sent a 6-digit code to {address}. It is valid for {CodeLifetime.TotalMinutes:0} minutes.",
            address!, username!, expiresAt));
    }

    public static string EmailBody(string code) =>
        $"""
        Hello,

        Your verification code for Finance Tracker is: {code}

        The code is valid for {CodeLifetime.TotalMinutes:0} minutes. If you did not sign up, you can ignore this email.
        """;

    private static string? ValidateEmail(string? value, Dictionary<string, string[]> errors)
    {
        var address = value?.Trim();
        if (string.IsNullOrEmpty(address))
            errors["email"] = ["Email is required."];
        else if (address.Length > MaxEmailLength)
            errors["email"] = [$"Email can be at most {MaxEmailLength} characters."];
        else if (!MailAddress.TryCreate(address, out var parsed) || parsed.Address != address || !parsed.Host.Contains('.'))
            errors["email"] = ["Email is not a valid email address."];
        else
            return address;
        return null;
    }

    private static string? ValidateUsername(string? value, Dictionary<string, string[]> errors)
    {
        var username = value?.Trim();
        if (string.IsNullOrEmpty(username))
            errors["username"] = ["Username is required."];
        else if (username.Length < MinUsernameLength || username.Length > MaxUsernameLength)
            errors["username"] = [$"Username must be {MinUsernameLength} to {MaxUsernameLength} characters."];
        else if (username.Any(char.IsWhiteSpace))
            errors["username"] = ["Username cannot contain spaces."];
        else if (username.Contains('@'))
            errors["username"] = ["Username cannot contain @."];
        else
            return username;
        return null;
    }

    private static void ValidatePassword(string? value, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrEmpty(value))
            errors["password"] = ["Password is required."];
        else if (value.Length < MinPasswordLength)
            errors["password"] = [$"Password must be at least {MinPasswordLength} characters."];
        else if (value.Length > MaxPasswordLength)
            errors["password"] = [$"Password can be at most {MaxPasswordLength} characters."];
        else if (value.All(char.IsLetter))
            errors["password"] = ["Password must contain at least one digit or symbol."];
    }
}
