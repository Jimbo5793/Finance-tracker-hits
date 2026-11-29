using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FinancialApp.BLL.Services;
using FinancialApp.DB.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.API.Tests;

/// <summary>
/// POST /auth/signup sends the verification code by email (T3FIN-137), one test per check.
/// Emails go to <see cref="ApiFactory.Emails"/>; <see cref="MailpitTests"/> does the same with a real mail server.
/// </summary>
[Collection(ApiCollection.Name)]
public partial class SignupTests(ApiFactory api)
{
    private static readonly PasswordHasher<User> Hasher = new();

    // --- Check 1: one email with a 6-digit code and the 10 minutes text ---------------

    [Fact]
    public async Task Signup_SendsOneEmail_With6DigitCode_AndThe10MinutesText()
    {
        var email = NewEmail();
        var before = DateTime.UtcNow;

        var response = await PostAsync($$"""{ "email": "{{email}}", "password": "correct horse" }""");

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(email, doc.RootElement.GetProperty("email").GetString());
        var expiresAt = doc.RootElement.GetProperty("expiresAt").GetDateTime();
        Assert.InRange(expiresAt, before.AddMinutes(10), DateTime.UtcNow.AddMinutes(10));

        var mail = Assert.Single(api.Emails.SentTo(email));
        Assert.Equal(SignupService.EmailSubject, mail.Subject);
        Assert.Contains("10 minutes", mail.Body);
        var code = CodeIn(mail.Body);
        Assert.Matches("^[0-9]{6}$", code);
    }

    [Fact]
    public async Task Signup_SavesAPendingSignup_WithHashedCodeAndPassword()
    {
        var email = NewEmail();

        await SignupAsync(email, "correct horse");

        var code = CodeIn(Assert.Single(api.Emails.SentTo(email)).Body);
        var saved = await PendingAsync(email);
        Assert.NotNull(saved);
        Assert.DoesNotContain(code, saved.CodeHash);
        Assert.DoesNotContain("correct horse", saved.PasswordHash);
        Assert.Equal(PasswordVerificationResult.Success, Hasher.VerifyHashedPassword(new User(), saved.CodeHash, code));
        Assert.Equal(PasswordVerificationResult.Success, Hasher.VerifyHashedPassword(new User(), saved.PasswordHash, "correct horse"));
        Assert.InRange(saved.ExpiresAt - saved.CreatedAt, TimeSpan.FromMinutes(9.9), TimeSpan.FromMinutes(10.1));
    }

    [Fact]
    public async Task SigningUpAgain_ReplacesThePendingSignup_WithANewCode()
    {
        var email = NewEmail();

        await SignupAsync(email, "first password");
        await SignupAsync(email.ToUpperInvariant(), "second password");

        var mails = api.Emails.SentTo(email);
        Assert.Equal(2, mails.Count);
        var saved = await PendingAsync(email);
        Assert.NotNull(saved);
        Assert.Equal(1, await api.QueryDbAsync(db => db.PendingSignups.CountAsync(p => p.Email == email)));
        Assert.Equal(PasswordVerificationResult.Success,
            Hasher.VerifyHashedPassword(new User(), saved.CodeHash, CodeIn(mails[1].Body)));
        Assert.Equal(PasswordVerificationResult.Success,
            Hasher.VerifyHashedPassword(new User(), saved.PasswordHash, "second password"));
    }

    // --- Check 2: mail server down ---------------------------------------------------------

    [Fact]
    public async Task MailServerDown_Returns503_CouldNotSendTheEmail_AndNoPendingSignup()
    {
        var email = NewEmail();
        api.Emails.MakeUnreachable(email);

        var response = await PostAsync($$"""{ "email": "{{email}}", "password": "correct horse" }""");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Could not send the email. Try again.", doc.RootElement.GetProperty("title").GetString());
        Assert.Null(await PendingAsync(email));
    }

    // --- Check 3: the code is not in the logs ------------------------------------------------

    [Fact]
    public async Task Code_IsNotInTheLogs_NorInTheAnswer()
    {
        var email = NewEmail();
        var linesBefore = api.Logs.Lines.Count;

        var response = await PostAsync($$"""{ "email": "{{email}}", "password": "correct horse" }""");

        var code = CodeIn(Assert.Single(api.Emails.SentTo(email)).Body);
        Assert.DoesNotContain(code, await response.Content.ReadAsStringAsync());
        var lines = api.Logs.Lines.Skip(linesBefore).ToList();
        Assert.Contains(lines, l => l.Contains("Verification code sent"));
        AssertNotInLogs(lines, code);
        AssertNotInLogs(lines, "correct horse");
    }

    [Fact]
    public async Task MailServerDown_TheLogSaysWhy_WithoutTheCode()
    {
        var email = NewEmail();
        api.Emails.MakeUnreachable(email);
        var linesBefore = api.Logs.Lines.Count;

        await PostAsync($$"""{ "email": "{{email}}", "password": "correct horse" }""");

        var lines = api.Logs.Lines.Skip(linesBefore).ToList();
        var warning = Assert.Single(lines, l => l.Contains("Could not send the verification email"));
        Assert.Contains("Failure sending mail.", warning);
        Assert.DoesNotContain(email, warning);
    }

    [Fact]
    public async Task Login_PasswordIsNotInTheLogs()
    {
        var linesBefore = api.Logs.Lines.Count;

        await api.ClientFor(null).PostAsync("/auth/login", Json("""{ "username": "nobody", "password": "login secret 42" }"""));

        AssertNotInLogs(api.Logs.Lines.Skip(linesBefore), "login secret 42");
    }

    // --- Validation -----------------------------------------------------------------------------

    [Theory]
    [InlineData("email", """{ "password": "correct horse" }""")]
    [InlineData("email", """{ "email": "   ", "password": "correct horse" }""")]
    [InlineData("email", """{ "email": "not-an-email", "password": "correct horse" }""")]
    [InlineData("email", """{ "email": "a@b", "password": "correct horse" }""")]
    [InlineData("email", """{ "email": "Ann <ann@test.local>", "password": "correct horse" }""")]
    [InlineData("email", """{ "email": "{long}@test.local", "password": "correct horse" }""")]
    [InlineData("password", """{ "email": "{email}" }""")]
    [InlineData("password", """{ "email": "{email}", "password": "" }""")]
    [InlineData("password", """{ "email": "{email}", "password": "1234567" }""")]
    [InlineData("password", """{ "email": "{email}", "password": "{long}" }""")]
    public async Task InvalidField_Returns400NamingTheField_AndSendsNothing(string field, string body)
    {
        var email = NewEmail();

        var response = await PostAsync(body.Replace("{email}", email).Replace("{long}", new string('a', 250)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([field], await ErrorFieldsAsync(response));
        Assert.Empty(api.Emails.SentTo(email));
        Assert.Null(await PendingAsync(email));
    }

    [Fact]
    public async Task EmailOfAnExistingUser_IsRefused_IgnoringCase()
    {
        var userId = await api.CreateUserAsync();
        var existing = await api.QueryDbAsync(db => db.Users.Where(u => u.Id == userId).Select(u => u.Email).SingleAsync());

        var response = await PostAsync($$"""{ "email": "{{existing.ToUpperInvariant()}}", "password": "correct horse" }""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["email"], await ErrorFieldsAsync(response));
        Assert.Empty(api.Emails.SentTo(existing));
    }

    [Fact]
    public async Task Email_IsTrimmed()
    {
        var email = NewEmail();

        await SignupAsync($"  {email}  ", "correct horse");

        Assert.Single(api.Emails.SentTo(email));
        Assert.NotNull(await PendingAsync(email));
    }

    // --- Helpers ----------------------------------------------------------------------------------

    [GeneratedRegex(@"\b[0-9]{6}\b")]
    private static partial Regex CodePattern();

    private static void AssertNotInLogs(IEnumerable<string> lines, string secret)
    {
        var leaks = lines.Where(l => l.Contains(secret)).ToList();
        Assert.True(leaks.Count == 0, $"\"{secret}\" is in the logs:\n" + string.Join("\n", leaks));
    }

    private static string CodeIn(string body) => CodePattern().Match(body).Value;

    private static string NewEmail() => $"{Guid.NewGuid():N}@signup.test";

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    /// <summary>Without a token: signing up does not need one.</summary>
    private Task<HttpResponseMessage> PostAsync(string json) =>
        api.ClientFor(null).PostAsync("/auth/signup", Json(json));

    private async Task SignupAsync(string email, string password)
    {
        var response = await PostAsync($$"""{ "email": "{{email}}", "password": "{{password}}" }""");
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    private Task<PendingSignup?> PendingAsync(string email) =>
        api.QueryDbAsync(db => db.PendingSignups.AsNoTracking().SingleOrDefaultAsync(p => p.Email == email));

    private static async Task<string[]> ErrorFieldsAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray();
    }
}
