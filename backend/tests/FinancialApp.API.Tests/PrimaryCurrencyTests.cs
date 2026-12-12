using System.Net;
using System.Text.Json;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.API.Tests;

/// <summary>GET and PUT /users/me/primary-currency (T3FIN-165), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class PrimaryCurrencyTests(ApiFactory api)
{
    private const string Url = "/users/me/primary-currency";

    // --- Check 1: empty for a new user -----------------------------------------------------------

    [Fact]
    public async Task NewUser_HasNoPrimaryCurrency()
    {
        var userId = await api.CreateUserAsync();

        var json = await api.GetJsonAsync(userId, Url);

        Assert.Equal(JsonValueKind.Null, json.GetProperty("primaryCurrency").ValueKind);
    }

    // --- Check 2: PUT RUB, then GET (a new login is a new request with the same user) --------------

    [Fact]
    public async Task PutRub_AnswersRub_AndGetReturnsRub()
    {
        var userId = await api.CreateUserAsync();

        var response = await Put(userId, """{ "primaryCurrency": "RUB" }""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("RUB", (await response.JsonAsync()).GetProperty("primaryCurrency").GetString());
        Assert.Equal("RUB", (await api.GetJsonAsync(userId, Url)).GetProperty("primaryCurrency").GetString());
        Assert.Equal("RUB", await SavedAsync(userId));
    }

    [Fact]
    public async Task LowerCaseCode_IsSavedInCapitals()
    {
        var userId = await api.CreateUserAsync();

        await Put(userId, """{ "primaryCurrency": " eur " }""");

        Assert.Equal("EUR", await SavedAsync(userId));
    }

    [Fact]
    public async Task Change_IsWrittenToTheAuditLog()
    {
        var userId = await api.CreateUserAsync();
        await Put(userId, """{ "primaryCurrency": "RUB" }""");
        await Put(userId, """{ "primaryCurrency": "EUR" }""");

        var entries = await api.QueryDbAsync(db => db.AuditLog
            .Where(a => a.UserId == userId && a.Action == AuditActions.PrimaryCurrencyChanged)
            .OrderBy(a => a.Id).Select(a => a.Data).ToListAsync());

        Assert.Equal(2, entries.Count);
        using var data = JsonDocument.Parse(entries[1]);
        Assert.Equal("RUB", data.RootElement.GetProperty("old").GetString());
        Assert.Equal("EUR", data.RootElement.GetProperty("new").GetString());
    }

    // --- Check 3: empty value ----------------------------------------------------------------------

    [Theory]
    [InlineData("""{ "primaryCurrency": "" }""")]
    [InlineData("""{ "primaryCurrency": "   " }""")]
    [InlineData("""{ "primaryCurrency": null }""")]
    [InlineData("""{ }""")]
    public async Task EmptyValue_IsAnErrorNamingTheField_AndTheSavedCurrencyStays(string body)
    {
        var userId = await api.CreateUserAsync();
        await Put(userId, """{ "primaryCurrency": "RUB" }""");

        var response = await Put(userId, body);

        await AssertFieldErrorAsync(response);
        Assert.Equal("RUB", await SavedAsync(userId));
    }

    // --- Check 4: code not in the list ---------------------------------------------------------------

    [Theory]
    [InlineData("XYZ")]
    [InlineData("RUBB")]
    public async Task UnknownCode_IsAnErrorNamingTheField(string code)
    {
        var userId = await api.CreateUserAsync();

        var response = await Put(userId, $$"""{ "primaryCurrency": "{{code}}" }""");

        await AssertFieldErrorAsync(response);
        Assert.Null(await SavedAsync(userId));
    }

    // --- Check 5: changing it touches no operation or wallet ---------------------------------------

    [Fact]
    public async Task ChangeRubToEur_LeavesOperationsAndWalletsUnchanged()
    {
        var userId = await api.CreateUserAsync();
        await Put(userId, """{ "primaryCurrency": "RUB" }""");
        var wallet = await api.CreateWalletAsync(userId, "Card", "RUB", 1000);
        var expense = await api.AddExpenseAsync(userId, wallet, 300);
        var before = await SnapshotAsync(wallet, expense);

        await Put(userId, """{ "primaryCurrency": "EUR" }""");

        Assert.Equal(before, await SnapshotAsync(wallet, expense));
        var wallets = await api.GetJsonAsync(userId, "/wallets");
        Assert.Equal(700m, wallets[0].GetProperty("balance").GetDecimal());
        Assert.Equal("RUB", wallets[0].GetProperty("currency").GetString());
    }

    // --- Check 6: no login ---------------------------------------------------------------------------

    [Fact]
    public async Task WithoutLogin_IsNotAuthorized()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.SendAsync(HttpMethod.Get, null, Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await api.SendAsync(HttpMethod.Put, null, Url, """{ "primaryCurrency": "RUB" }""")).StatusCode);
    }

    private Task<HttpResponseMessage> Put(int userId, string body) => api.SendAsync(HttpMethod.Put, userId, Url, body);

    private Task<string?> SavedAsync(int userId) =>
        api.QueryDbAsync(db => db.Users.Where(u => u.Id == userId).Select(u => u.PrimaryCurrency).SingleAsync());

    private Task<string> SnapshotAsync(int walletId, int operationId) => api.QueryDbAsync(async db =>
    {
        var w = await db.Wallets.AsNoTracking().SingleAsync(x => x.Id == walletId);
        var o = await db.Operations.AsNoTracking().SingleAsync(x => x.Id == operationId);
        return $"{w.CurrencyCode} {w.StartingBalance} {w.UpdatedAt:O} | {o.Amount} {o.WalletId}";
    });

    private static async Task AssertFieldErrorAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.JsonAsync()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("primaryCurrency", out _), errors.ToString());
    }
}
