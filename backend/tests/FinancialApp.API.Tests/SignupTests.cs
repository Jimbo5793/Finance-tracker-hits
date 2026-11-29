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
/// POST /auth/signup: the endpoint (T3FIN-136) and the verification email (T3FIN-137), one test per check.
/// Emails go to <see cref="ApiFactory.Emails"/>; <see cref="MailpitTests"/> does the same with a real mail server.
/// Plain HTTP (T3FIN-136 check 6) is redirected by the Caddy proxy in docker-compose, not by the backend.
/// </summary>
[Collection(ApiCollection.Name)]
public partial class SignupTests(ApiFactory api)
{
    private const string Password = "correct horse 1";
    private static readonly PasswordHasher<User> Hasher = new();

    // --- T3FIN-136 check 1: valid sign-up ------------------------------------------------------

    [Fact]
    public async Task ValidSignup_AnswerSaysTheCodeWasSent_AndOnePendingSignupWithHashedPasswordAndCode()
    {
        var (email, username) = (NewEmail(), NewUsername());

        var response = await PostAsync(Body(email, username, Password));

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal($"We sent a 6-digit code to {email}. It is valid for 10 minutes.",
            doc.RootElement.GetProperty("message").GetString());
        Assert.Equal(email, doc.RootElement.GetProperty("email").GetString());
        Assert.Equal(username, doc.RootElement.GetProperty("username").GetString());

        var code = CodeIn(Assert.Single(api.Emails.SentTo(email)).Body);
        var saved = Assert.Single(await PendingListAsync(email));
        Assert.Equal(username, saved.Username);
        Assert.DoesNotContain(code, saved.CodeHash);
        Assert.DoesNotContain(Password, saved.PasswordHash);
        Assert.True(Verifies(saved.CodeHash, code));
        Assert.True(Verifies(saved.PasswordHash, Password));
        Assert.InRange(saved.ExpiresAt - saved.CreatedAt, TimeSpan.FromMinutes(9.9), TimeSpan.FromMinutes(10.1));
    }

    [Theory]
    [InlineData("abcdefg1")]
    [InlineData("abcdefg!")]
    [InlineData("12345678")]
    [InlineData("correct horse")]
    public async Task PasswordWithADigitOrSymbol_IsAccepted(string password)
    {
        var response = await PostAsync(Body(NewEmail(), NewUsername(), password));

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    // --- T3FIN-136 check 2: each wrong value names its field -------------------------------------

    [Theory]
    // the five values of the check
    [InlineData("username", "ab", null, null)]
    [InlineData("username", "ann smith", null, null)]
    [InlineData("email", null, "abc", null)]
    [InlineData("password", null, null, "abcdef1")]
    [InlineData("password", null, null, "onlyletters")]
    // more of the same
    [InlineData("username", "", null, null)]
    [InlineData("username", "   ", null, null)]
    [InlineData("username", "ann@home", null, null)]
    [InlineData("username", "a234567890123456789012345678901", null, null)]
    [InlineData("username", "ann\tsmith", null, null)]
    [InlineData("email", null, "", null)]
    [InlineData("email", null, "a@b", null)]
    [InlineData("email", null, "Ann <ann@test.local>", null)]
    [InlineData("password", null, null, "")]
    [InlineData("password", null, null, "ÄÖÜäöüßé")]
    public async Task WrongValue_Returns400NamingTheField_AndSendsNothing(
        string field, string? username, string? email, string? password)
    {
        var validEmail = NewEmail();

        var response = await PostAsync(Body(email ?? validEmail, username ?? NewUsername(), password ?? Password));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([field], await ErrorFieldsAsync(response));
        Assert.Empty(api.Emails.SentTo(validEmail));
        Assert.Empty(await PendingListAsync(validEmail));
    }

    [Theory]
    [InlineData("email", """{ "username": "{username}", "password": "correct horse 1" }""")]
    [InlineData("username", """{ "email": "{email}", "password": "correct horse 1" }""")]
    [InlineData("password", """{ "email": "{email}", "username": "{username}" }""")]
    [InlineData("email", """{ "email": "{long}@test.local", "username": "{username}", "password": "correct horse 1" }""")]
    [InlineData("password", """{ "email": "{email}", "username": "{username}", "password": "1{long}" }""")]
    public async Task MissingOrTooLongValue_Returns400NamingTheField(string field, string body)
    {
        var response = await PostAsync(body
            .Replace("{email}", NewEmail())
            .Replace("{username}", NewUsername())
            .Replace("{long}", new string('a', 250)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([field], await ErrorFieldsAsync(response));
    }

    [Fact]
    public async Task SeveralWrongValues_AreAllNamed()
    {
        var response = await PostAsync(Body("abc", "ab", "onlyletters"));

        Assert.Equal(["email", "password", "username"], await ErrorFieldsAsync(response));
    }

    // --- T3FIN-136 check 3: username or email already used -----------------------------------------

    [Fact]
    public async Task UsernameOfAnExistingUser_Returns400NamingUsername_IgnoringCase()
    {
        var (_, existingUsername) = await CreateUserAsync();
        var email = NewEmail();

        var response = await PostAsync(Body(email, existingUsername.ToUpperInvariant(), Password));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["username"], await ErrorFieldsAsync(response));
        Assert.Empty(api.Emails.SentTo(email));
    }

    [Fact]
    public async Task EmailOfAnExistingUser_Returns400NamingEmail_IgnoringCase()
    {
        var (existingEmail, _) = await CreateUserAsync();

        var response = await PostAsync(Body(existingEmail.ToUpperInvariant(), NewUsername(), Password));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["email"], await ErrorFieldsAsync(response));
        Assert.Empty(api.Emails.SentTo(existingEmail));
    }

    // --- T3FIN-136 check 4: the same sign-up again ---------------------------------------------------

    [Fact]
    public async Task SameSignupAgain_StillOnePendingSignup_AndOnlyTheNewCodeWorks()
    {
        var (email, username) = (NewEmail(), NewUsername());

        await SignupAsync(email, username, Password);
        await SignupAsync(email, username, Password);

        var mails = api.Emails.SentTo(email);
        Assert.Equal(2, mails.Count);
        var (oldCode, newCode) = (CodeIn(mails[0].Body), CodeIn(mails[1].Body));
        var saved = Assert.Single(await PendingListAsync(email));
        Assert.True(Verifies(saved.CodeHash, newCode));
        if (oldCode != newCode) // one chance in a million that both codes are the same
            Assert.False(Verifies(saved.CodeHash, oldCode));
    }

    [Fact]
    public async Task SignupAgain_WithOtherCaseAndValues_ReplacesThePendingSignup()
    {
        var email = NewEmail();

        await SignupAsync(email, NewUsername(), "first password 1");
        var newUsername = NewUsername();
        await SignupAsync(email.ToUpperInvariant(), newUsername, "second password 2");

        var saved = Assert.Single(await PendingListAsync(email));
        Assert.Equal(newUsername, saved.Username);
        Assert.True(Verifies(saved.PasswordHash, "second password 2"));
    }

    // --- T3FIN-136 check 5 / T3FIN-137 check 3: password and code not in logs or answer ----------------

    [Fact]
    public async Task PasswordAndCode_AreNotInTheLogs_NorInTheAnswer()
    {
        var email = NewEmail();
        var linesBefore = api.Logs.Lines.Count;

        var response = await PostAsync(Body(email, NewUsername(), Password));

        var answer = await response.Content.ReadAsStringAsync();
        var code = CodeIn(Assert.Single(api.Emails.SentTo(email)).Body);
        Assert.DoesNotContain(code, answer);
        Assert.DoesNotContain(Password, answer);
        var lines = api.Logs.Lines.Skip(linesBefore).ToList();
        Assert.Contains(lines, l => l.Contains("Verification code sent"));
        AssertNotInLogs(lines, code);
        AssertNotInLogs(lines, Password);
    }

    [Fact]
    public async Task RefusedSignup_PasswordIsNotInTheLogs_NorInTheAnswer()
    {
        const string password = "lettersonly";
        var linesBefore = api.Logs.Lines.Count;

        var response = await PostAsync(Body(NewEmail(), "ab", password));

        Assert.DoesNotContain(password, await response.Content.ReadAsStringAsync());
        AssertNotInLogs(api.Logs.Lines.Skip(linesBefore), password);
    }

    [Fact]
    public async Task Login_PasswordIsNotInTheLogs()
    {
        var linesBefore = api.Logs.Lines.Count;

        await api.ClientFor(null).PostAsync("/auth/login", Json("""{ "username": "nobody", "password": "login secret 42" }"""));

        AssertNotInLogs(api.Logs.Lines.Skip(linesBefore), "login secret 42");
    }

    // --- T3FIN-137 checks 1 and 2: the email ---------------------------------------------------------

    [Fact]
    public async Task Signup_SendsOneEmail_With6DigitCode_AndThe10MinutesText()
    {
        var email = NewEmail();
        var before = DateTime.UtcNow;

        var response = await PostAsync(Body(email, NewUsername(), Password));

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var expiresAt = doc.RootElement.GetProperty("expiresAt").GetDateTime();
        Assert.InRange(expiresAt, before.AddMinutes(10), DateTime.UtcNow.AddMinutes(10));

        var mail = Assert.Single(api.Emails.SentTo(email));
        Assert.Equal(SignupService.EmailSubject, mail.Subject);
        Assert.Contains("10 minutes", mail.Body);
        Assert.Matches("^[0-9]{6}$", CodeIn(mail.Body));
    }

    [Fact]
    public async Task MailServerDown_Returns503_CouldNotSendTheEmail_AndNoPendingSignup()
    {
        var email = NewEmail();
        api.Emails.MakeUnreachable(email);

        var response = await PostAsync(Body(email, NewUsername(), Password));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Could not send the email. Try again.", doc.RootElement.GetProperty("title").GetString());
        Assert.Empty(await PendingListAsync(email));
    }

    [Fact]
    public async Task MailServerDown_TheLogSaysWhy_WithoutTheAddress()
    {
        var email = NewEmail();
        api.Emails.MakeUnreachable(email);
        var linesBefore = api.Logs.Lines.Count;

        await PostAsync(Body(email, NewUsername(), Password));

        var lines = api.Logs.Lines.Skip(linesBefore).ToList();
        var warning = Assert.Single(lines, l => l.Contains("Could not send the verification email"));
        Assert.Contains("Failure sending mail.", warning);
        Assert.DoesNotContain(email, warning);
    }

    // --- Other ---------------------------------------------------------------------------------------

    [Fact]
    public async Task EmailAndUsername_AreTrimmed()
    {
        var (email, username) = (NewEmail(), NewUsername());

        await SignupAsync($"  {email}  ", $"  {username}  ", Password);

        Assert.Single(api.Emails.SentTo(email));
        Assert.Equal(username, Assert.Single(await PendingListAsync(email)).Username);
    }

    // --- Helpers ---------------------------------------------------------------------------------------

    [GeneratedRegex(@"\b[0-9]{6}\b")]
    private static partial Regex CodePattern();

    private static void AssertNotInLogs(IEnumerable<string> lines, string secret)
    {
        var leaks = lines.Where(l => l.Contains(secret)).ToList();
        Assert.True(leaks.Count == 0, $"\"{secret}\" is in the logs:\n" + string.Join("\n", leaks));
    }

    private static bool Verifies(string hash, string value) =>
        Hasher.VerifyHashedPassword(new User(), hash, value) != PasswordVerificationResult.Failed;

    private static string CodeIn(string body) => CodePattern().Match(body).Value;

    private static string NewEmail() => $"{Guid.NewGuid():N}@signup.test";

    private static string NewUsername() => "u" + Guid.NewGuid().ToString("N")[..20];

    private static string Body(string email, string username, string password) =>
        JsonSerializer.Serialize(new { email, username, password });

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    /// <summary>Without a token: signing up does not need one.</summary>
    private Task<HttpResponseMessage> PostAsync(string json) =>
        api.ClientFor(null).PostAsync("/auth/signup", Json(json));

    private async Task SignupAsync(string email, string username, string password)
    {
        var response = await PostAsync(Body(email, username, password));
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    /// <summary>A real user with an email and a username.</summary>
    private Task<(string Email, string Username)> CreateUserAsync() => api.QueryDbAsync(async db =>
    {
        var user = new User { Email = NewEmail(), Username = NewUsername() };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return (user.Email, user.Username);
    });

    private Task<List<PendingSignup>> PendingListAsync(string email) =>
        api.QueryDbAsync(db => db.PendingSignups.AsNoTracking().Where(p => p.Email == email).ToListAsync());

    private static async Task<string[]> ErrorFieldsAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray();
    }
}
