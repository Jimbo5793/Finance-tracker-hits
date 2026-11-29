using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FinancialApp.DB.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.API.Tests;

/// <summary>POST /auth/verify turns a pending sign-up into a user (T3FIN-138), one test per check.</summary>
[Collection(ApiCollection.Name)]
public partial class VerifySignupTests(ApiFactory api)
{
    private const string Password = "correct horse 1";

    // --- Check 1: the right code ------------------------------------------------------------

    [Fact]
    public async Task RightCode_CreatesTheUser_DeletesThePendingSignup_AndTheUserCanLogIn()
    {
        var (email, username) = (NewEmail(), NewUsername());
        var code = await SignupAsync(email, username);

        var response = await VerifyAsync(email, code);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var id = doc.RootElement.GetProperty("id").GetInt32();
        Assert.Equal(email, doc.RootElement.GetProperty("email").GetString());
        Assert.Equal(username, doc.RootElement.GetProperty("username").GetString());

        var user = await api.QueryDbAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Id == id));
        Assert.Equal(email, user.Email);
        Assert.Equal(username, user.Username);
        Assert.Equal(PasswordVerificationResult.Success,
            new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash!, Password));
        Assert.Null(await PendingAsync(email));

        // the user can log in with the username and with the email
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(username, Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email, Password)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(username, "wrong password 1")).StatusCode);
    }

    [Fact]
    public async Task CreatedUser_IsWrittenToTheAuditLog()
    {
        var (email, username) = (NewEmail(), NewUsername());
        var code = await SignupAsync(email, username);

        var id = await CreatedIdAsync(await VerifyAsync(email, code));

        var entry = await api.QueryDbAsync(db => db.AuditLog.SingleAsync(a => a.EntityType == "user" && a.EntityId == id));
        Assert.Equal(id, entry.UserId);
        Assert.Equal(AuditActions.UserCreated, entry.Action);
        using var data = JsonDocument.Parse(entry.Data);
        Assert.Equal(email, data.RootElement.GetProperty("email").GetString());
        Assert.Equal(username, data.RootElement.GetProperty("username").GetString());
        Assert.DoesNotContain("password", entry.Data, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Email_IsTrimmed_AndCaseIsIgnored()
    {
        var email = NewEmail();
        var code = await SignupAsync(email, NewUsername());

        var response = await VerifyAsync($"  {email.ToUpperInvariant()}  ", $" {code} ");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task RightCode_SecondTime_SaysSignUpAgain()
    {
        var email = NewEmail();
        var code = await SignupAsync(email, NewUsername());
        await CreatedIdAsync(await VerifyAsync(email, code));

        var again = await VerifyAsync(email, code);

        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Equal("Sign up again.", await TitleAsync(again));
    }

    // --- Check 2: wrong codes -----------------------------------------------------------------

    [Fact]
    public async Task WrongCode_SaysTheCodeIsWrong_With4TriesLeft()
    {
        var email = NewEmail();
        var code = await SignupAsync(email, NewUsername());

        var response = await VerifyAsync(email, Wrong(code));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(4, doc.RootElement.GetProperty("triesLeft").GetInt32());
        Assert.Equal("The code is wrong. 4 tries left.",
            doc.RootElement.GetProperty("errors").GetProperty("code")[0].GetString());
        Assert.Equal(1, (await PendingAsync(email))!.FailedAttempts);
    }

    [Fact]
    public async Task FiveWrongCodes_DeleteThePendingSignup_AndTheRightCodeNoLongerWorks()
    {
        var email = NewEmail();
        var code = await SignupAsync(email, NewUsername());

        var messages = new List<string>();
        for (var i = 0; i < 5; i++)
        {
            var response = await VerifyAsync(email, Wrong(code));
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(4 - i, doc.RootElement.GetProperty("triesLeft").GetInt32());
            messages.Add(doc.RootElement.GetProperty("errors").GetProperty("code")[0].GetString()!);
        }

        Assert.Equal([
            "The code is wrong. 4 tries left.",
            "The code is wrong. 3 tries left.",
            "The code is wrong. 2 tries left.",
            "The code is wrong. 1 try left.",
            "The code is wrong. No tries left. Sign up again.",
        ], messages);
        Assert.Null(await PendingAsync(email));

        var right = await VerifyAsync(email, code);
        Assert.Equal(HttpStatusCode.NotFound, right.StatusCode);
        Assert.Equal("Sign up again.", await TitleAsync(right));
        Assert.False(await UserExistsAsync(email));
    }

    [Fact]
    public async Task RightCode_AfterFourWrongCodes_StillWorks()
    {
        var email = NewEmail();
        var code = await SignupAsync(email, NewUsername());
        for (var i = 0; i < 4; i++)
            await VerifyAsync(email, Wrong(code));

        var response = await VerifyAsync(email, code);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task ManyWrongCodesAtOnce_StillOnlyFiveTries()
    {
        var email = NewEmail();
        var code = await SignupAsync(email, NewUsername());

        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => VerifyAsync(email, Wrong(code))));

        Assert.Null(await PendingAsync(email));
        Assert.Equal(HttpStatusCode.NotFound, (await VerifyAsync(email, code)).StatusCode);
    }

    [Fact]
    public async Task SigningUpAgain_StartsWithFiveNewTries()
    {
        var (email, username) = (NewEmail(), NewUsername());
        var first = await SignupAsync(email, username);
        for (var i = 0; i < 3; i++)
            await VerifyAsync(email, Wrong(first));

        var second = await SignupAsync(email, username);
        var response = await VerifyAsync(email, Wrong(second));

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(4, doc.RootElement.GetProperty("triesLeft").GetInt32());
    }

    [Theory]
    [InlineData("code", "{email}", "")]
    [InlineData("code", "{email}", "abc")]
    [InlineData("code", "{email}", "12345")]
    [InlineData("code", "{email}", "1234567")]
    [InlineData("code", "{email}", "12 456")]
    [InlineData("email", "", "{code}")]
    public async Task MalformedValue_Returns400NamingTheField_AndDoesNotCountAsATry(string field, string email, string code)
    {
        var address = NewEmail();
        var right = await SignupAsync(address, NewUsername());

        var response = await VerifyAsync(email.Replace("{email}", address), code.Replace("{code}", right));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([field], await ErrorFieldsAsync(response));
        Assert.Equal(0, (await PendingAsync(address))!.FailedAttempts);
    }

    // --- Check 3: expired code ----------------------------------------------------------------------

    [Fact]
    public async Task ExpiredCode_SaysTheCodeHasExpired_AndCreatesNoUser()
    {
        var email = NewEmail();
        var code = await SignupAsync(email, NewUsername());
        await api.QueryDbAsync(db => db.PendingSignups.Where(p => p.Email == email)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.ExpiresAt, DateTime.UtcNow.AddSeconds(-1))));

        var response = await VerifyAsync(email, code);

        Assert.Equal(HttpStatusCode.Gone, response.StatusCode);
        Assert.Equal("The code has expired. Sign up again.", await TitleAsync(response));
        Assert.False(await UserExistsAsync(email));
        Assert.Null(await PendingAsync(email));
    }

    // --- Check 4: no pending sign-up ------------------------------------------------------------------

    [Fact]
    public async Task EmailWithoutPendingSignup_SaysSignUpAgain()
    {
        var response = await VerifyAsync(NewEmail(), "123456");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Sign up again.", await TitleAsync(response));
    }

    // --- Check 5: username or email taken after the sign-up started ------------------------------------

    [Fact]
    public async Task UsernameTakenAfterTheSignupStarted_NamesTheUsernameField()
    {
        var (email, username) = (NewEmail(), NewUsername());
        var code = await SignupAsync(email, username);
        await CreateUserAsync(NewEmail(), username.ToUpperInvariant());

        var response = await VerifyAsync(email, code);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["username"], await ErrorFieldsAsync(response));
        Assert.False(await UserExistsAsync(email));
        Assert.Null(await PendingAsync(email));
    }

    [Fact]
    public async Task EmailTakenAfterTheSignupStarted_NamesTheEmailField()
    {
        var email = NewEmail();
        var code = await SignupAsync(email, NewUsername());
        await CreateUserAsync(email, NewUsername());

        var response = await VerifyAsync(email, code);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["email"], await ErrorFieldsAsync(response));
    }

    // --- The code and the password stay out of the logs -------------------------------------------------

    [Fact]
    public async Task CodeAndPassword_AreNotInTheLogs_NorInTheAnswer()
    {
        var email = NewEmail();
        var code = await SignupAsync(email, NewUsername());
        var linesBefore = api.Logs.Lines.Count;

        var wrong = await VerifyAsync(email, Wrong(code));
        var right = await VerifyAsync(email, code);

        foreach (var answer in new[] { await wrong.Content.ReadAsStringAsync(), await right.Content.ReadAsStringAsync() })
        {
            Assert.DoesNotContain(code, answer);
            Assert.DoesNotContain(Wrong(code), answer);
        }
        var lines = api.Logs.Lines.Skip(linesBefore).ToList();
        Assert.Contains(lines, l => l.Contains("Sign-up verified"));
        foreach (var secret in new[] { code, Wrong(code), Password })
        {
            var leaks = lines.Where(l => l.Contains(secret)).ToList();
            Assert.True(leaks.Count == 0, $"\"{secret}\" is in the logs:\n" + string.Join("\n", leaks));
        }
    }

    // --- Helpers -------------------------------------------------------------------------------------------

    [GeneratedRegex(@"\b[0-9]{6}\b")]
    private static partial Regex CodePattern();

    private static string NewEmail() => $"{Guid.NewGuid():N}@verify.test";

    private static string NewUsername() => "v" + Guid.NewGuid().ToString("N")[..20];

    /// <summary>Another 6-digit code than the right one.</summary>
    private static string Wrong(string code) =>
        ((int.Parse(code, CultureInfo.InvariantCulture) + 1) % 1_000_000).ToString("D6");

    private static StringContent Json(object body) =>
        new(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

    /// <summary>Signs up and returns the code from the email.</summary>
    private async Task<string> SignupAsync(string email, string username)
    {
        var before = api.Emails.SentTo(email).Count;
        var response = await api.ClientFor(null).PostAsync("/auth/signup", Json(new { email, username, password = Password }));
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return CodePattern().Match(api.Emails.SentTo(email)[before].Body).Value;
    }

    private Task<HttpResponseMessage> VerifyAsync(string email, string code) =>
        api.ClientFor(null).PostAsync("/auth/verify", Json(new { email, code }));

    private Task<HttpResponseMessage> LoginAsync(string username, string password) =>
        api.ClientFor(null).PostAsync("/auth/login", Json(new { username, password }));

    private static async Task<int> CreatedIdAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("id").GetInt32();
    }

    private static async Task<string?> TitleAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("title").GetString();
    }

    private Task CreateUserAsync(string email, string username) => api.QueryDbAsync(async db =>
    {
        db.Users.Add(new User { Email = email, Username = username });
        return await db.SaveChangesAsync();
    });

    private Task<bool> UserExistsAsync(string email) => api.QueryDbAsync(db => db.Users.AnyAsync(u => u.Email == email));

    private Task<PendingSignup?> PendingAsync(string email) =>
        api.QueryDbAsync(db => db.PendingSignups.AsNoTracking().SingleOrDefaultAsync(p => p.Email == email));

    private static async Task<string[]> ErrorFieldsAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray();
    }
}
