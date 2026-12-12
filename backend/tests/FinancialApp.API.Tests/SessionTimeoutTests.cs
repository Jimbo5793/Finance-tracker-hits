using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FinancialApp.DB.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace FinancialApp.API.Tests;

/// <summary>
/// The session ends after 30 minutes without calls (T3FIN-227), one test per check. These tests log in for real
/// (POST /auth/login and the JWT bearer check instead of TestAuthHandler) and move a fake clock instead of waiting.
/// </summary>
[Collection(ApiCollection.Name)]
public class SessionTimeoutTests(ApiFactory api)
{
    private const string Password = "session secret 42";

    // --- Check 1: 30 minutes without a call --------------------------------------------------------------

    [Fact]
    public async Task ThirtyMinutesWithoutACall_AnyCallIsNotAuthorized()
    {
        var (app, clock, client) = await LoggedInAsync();
        await using var _ = app;
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/wallets")).StatusCode);

        clock.Advance(TimeSpan.FromMinutes(30));

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/wallets")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/categories")).StatusCode);
    }

    [Fact]
    public async Task Timeout_ComesFromTheConfiguration()
    {
        var (app, clock, client) = await LoggedInAsync(idleMinutes: 5);
        await using var _ = app;

        clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/wallets")).StatusCode);
        Assert.Equal(30, new BLL.Models.SessionTimeoutOptions().IdleTimeoutMinutes);
    }

    // --- Check 2: a call after 29 minutes ---------------------------------------------------------------------

    [Fact]
    public async Task CallAfter29Minutes_Works_AndThe30MinutesStartAgain()
    {
        var (app, clock, client) = await LoggedInAsync();
        await using var _ = app;

        clock.Advance(TimeSpan.FromMinutes(29));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/wallets")).StatusCode);

        clock.Advance(TimeSpan.FromMinutes(29)); // 58 minutes after the login, 29 after the last call
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/wallets")).StatusCode);

        clock.Advance(TimeSpan.FromMinutes(30));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/wallets")).StatusCode);
    }

    // --- Check 3: a call every 20 minutes for an hour ------------------------------------------------------------

    [Fact]
    public async Task CallEvery20MinutesForAnHour_TheSessionStaysOpen()
    {
        var (app, clock, client) = await LoggedInAsync();
        await using var _ = app;

        for (var minute = 20; minute <= 80; minute += 20)
        {
            clock.Advance(TimeSpan.FromMinutes(20));
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/wallets")).StatusCode);
        }
    }

    [Fact]
    public async Task LoggedOutToken_StaysNotAuthorized()
    {
        var (app, _, client) = await LoggedInAsync();
        await using var _ = app;

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/auth/logout", null)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/wallets")).StatusCode);
    }

    /// <summary>The app with real logins and a fake clock, a new user with a password, and a client with their token.</summary>
    private async Task<(WebApplicationFactory<Program> App, FakeTimeProvider Clock, HttpClient Client)> LoggedInAsync(int idleMinutes = 30)
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var app = api.WithWebHostBuilder(b =>
        {
            b.UseSetting("Session:IdleTimeoutMinutes", idleMinutes.ToString());
            b.ConfigureTestServices(s =>
            {
                s.AddSingleton<TimeProvider>(clock);
                s.Configure<AuthenticationOptions>(o =>
                {
                    o.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
                    o.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                    o.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
                });
            });
        });

        var username = "s" + Guid.NewGuid().ToString("N")[..12];
        await api.QueryDbAsync(db =>
        {
            var user = new User { Email = $"{username}@test.local", Username = username };
            user.PasswordHash = new PasswordHasher<User>().HashPassword(user, Password);
            db.Users.Add(user);
            return db.SaveChangesAsync();
        });

        var client = app.CreateClient();
        var login = await client.PostAsJsonAsync("/auth/login", new { username, password = Password });
        login.EnsureSuccessStatusCode();
        var token = (await login.JsonAsync()).GetProperty("token").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (app, clock, client);
    }
}
