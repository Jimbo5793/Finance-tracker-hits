using System.Net;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.API.Tests;

/// <summary>PUT /wallets/{id}: rename and the currency lock (T3FIN-190), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class UpdateWalletTests(ApiFactory api)
{
    // --- Check 1: Card with 10 500 becomes Main card -----------------------------------------------------

    [Fact]
    public async Task RenameCard_ListShowsMainCard_WithTheSameBalanceAndOperations()
    {
        var userId = await api.CreateUserAsync();
        var card = await api.CreateWalletAsync(userId, "Card", "RUB", 10000);
        await api.AddIncomeAsync(userId, card, 1000);
        await api.AddExpenseAsync(userId, card, 500);

        var response = await Put(userId, card, """{ "name": "Main card" }""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.JsonAsync();
        Assert.Equal(("Main card", 10500m), (json.GetProperty("name").GetString(), json.GetProperty("balance").GetDecimal()));
        var wallet = (await api.GetJsonAsync(userId, "/wallets"))[0];
        Assert.Equal("Main card", wallet.GetProperty("name").GetString());
        Assert.Equal(10500m, wallet.GetProperty("balance").GetDecimal());
        Assert.Equal(2, (await api.GetJsonAsync(userId, $"/operations?walletId={card}")).GetArrayLength());
    }

    [Fact]
    public async Task Rename_IsWrittenToTheAuditLog_WithTheOldAndTheNewName()
    {
        var userId = await api.CreateUserAsync();
        var card = await api.CreateWalletAsync(userId, "Card");

        await Put(userId, card, """{ "name": "Main card" }""");

        var data = await api.QueryDbAsync(db => db.AuditLog
            .Where(a => a.EntityId == card && a.Action == AuditActions.WalletUpdated).Select(a => a.Data).SingleAsync());
        Assert.Contains("Card", data);
        Assert.Contains("Main card", data);
    }

    [Fact]
    public async Task SameNameInAnotherCase_OfTheSameWallet_IsFine()
    {
        var userId = await api.CreateUserAsync();
        var card = await api.CreateWalletAsync(userId, "Card");

        var response = await Put(userId, card, """{ "name": "CARD" }""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("CARD", (await response.JsonAsync()).GetProperty("name").GetString());
    }

    // --- Check 2: a name another wallet already has ---------------------------------------------------------

    [Theory]
    [InlineData("Cash")]
    [InlineData("cASH")]
    [InlineData(" cash ")]
    public async Task NameOfAnotherWallet_InAnyCase_IsAnErrorNamingTheField(string name)
    {
        var userId = await api.CreateUserAsync();
        var card = await api.CreateWalletAsync(userId, "Card");
        await api.CreateWalletAsync(userId, "Cash");

        var response = await Put(userId, card, $$"""{ "name": "{{name}}" }""");

        await AssertFieldErrorAsync(response, "name");
        Assert.Equal("Card", await NameAsync(card));
    }

    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"   \"")]
    public async Task EmptyName_IsAnErrorNamingTheField(string name)
    {
        var userId = await api.CreateUserAsync();
        var card = await api.CreateWalletAsync(userId, "Card");

        await AssertFieldErrorAsync(await Put(userId, card, $$"""{ "name": {{name}} }"""), "name");
    }

    // --- Check 3: the currency of a wallet with operations ------------------------------------------------------

    [Fact]
    public async Task CurrencyOfAWalletWithOperations_IsRefusedWithTheReason()
    {
        var userId = await api.CreateUserAsync();
        var card = await api.CreateWalletAsync(userId, "Card", "RUB", 1000);
        await api.AddExpenseAsync(userId, card, 100);
        await api.AddExpenseAsync(userId, card, 200);

        var response = await Put(userId, card, """{ "name": "Main card", "currency": "EUR" }""");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var title = (await response.JsonAsync()).GetProperty("title").GetString();
        Assert.Contains("currency", title);
        Assert.Contains("2 operations", title);
        var saved = await api.QueryDbAsync(db => db.Wallets.AsNoTracking().SingleAsync(w => w.Id == card));
        Assert.Equal(("Card", "RUB"), (saved.Name, saved.CurrencyCode));
    }

    [Fact]
    public async Task WalletThatOnlyReceivedATransfer_IsLockedToo()
    {
        var userId = await api.CreateUserAsync();
        var card = await api.CreateWalletAsync(userId, "Card", "RUB", 1000);
        var cash = await api.CreateWalletAsync(userId, "Cash", "RUB");
        await api.AddTransferAsync(userId, card, cash, 100);

        Assert.Equal(HttpStatusCode.Conflict, (await Put(userId, cash, """{ "currency": "EUR" }""")).StatusCode);
    }

    [Fact]
    public async Task CurrencyOfAWalletWithoutOperations_CanChange()
    {
        var userId = await api.CreateUserAsync();
        var card = await api.CreateWalletAsync(userId, "Card", "RUB", 1000);

        var response = await Put(userId, card, """{ "currency": "eur" }""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("EUR", (await response.JsonAsync()).GetProperty("currency").GetString());
    }

    [Fact]
    public async Task SameCurrencyAgain_IsNotAChange()
    {
        var userId = await api.CreateUserAsync();
        var card = await api.CreateWalletAsync(userId, "Card", "RUB", 1000);
        await api.AddExpenseAsync(userId, card, 100);

        Assert.Equal(HttpStatusCode.OK, (await Put(userId, card, """{ "name": "Main", "currency": "RUB" }""")).StatusCode);
    }

    [Fact]
    public async Task UnknownCurrency_IsAnErrorNamingTheField()
    {
        var userId = await api.CreateUserAsync();
        var card = await api.CreateWalletAsync(userId, "Card");

        await AssertFieldErrorAsync(await Put(userId, card, """{ "currency": "XYZ" }"""), "currency");
    }

    // --- Check 4: no login, and another user's wallet ----------------------------------------------------------------

    [Fact]
    public async Task WithoutLogin_IsNotAuthorized() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.SendAsync(HttpMethod.Put, null, "/wallets/11000001", """{ "name": "x" }""")).StatusCode);

    [Fact]
    public async Task WalletOfAnotherUser_IsNotFound()
    {
        var owner = await api.CreateUserAsync();
        var card = await api.CreateWalletAsync(owner, "Card");

        var response = await Put(await api.CreateUserAsync(), card, """{ "name": "Mine" }""");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Card", await NameAsync(card));
    }

    private Task<HttpResponseMessage> Put(int userId, int walletId, string body) =>
        api.SendAsync(HttpMethod.Put, userId, $"/wallets/{walletId}", body);

    private Task<string> NameAsync(int walletId) =>
        api.QueryDbAsync(db => db.Wallets.Where(w => w.Id == walletId).Select(w => w.Name).SingleAsync());

    private static async Task AssertFieldErrorAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty(field, out _));
    }
}
