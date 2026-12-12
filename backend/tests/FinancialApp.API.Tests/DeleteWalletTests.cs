using System.Net;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.API.Tests;

/// <summary>DELETE /wallets/{id} (T3FIN-191), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class DeleteWalletTests(ApiFactory api)
{
    // --- Check 1: Cash without operations ------------------------------------------------------------------

    [Fact]
    public async Task CashWithoutOperations_IsGoneFromTheListAndFromTheTotal()
    {
        await api.UseSimpleRatesAsync();
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        await api.CreateWalletAsync(userId, "Card", "RUB", 1000);
        var cash = await api.CreateWalletAsync(userId, "Cash", "RUB", 300);
        Assert.Equal(1300m, (await api.GetJsonAsync(userId, "/wallets/total")).GetProperty("total").GetDecimal());

        var response = await Delete(userId, cash);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var wallets = await api.GetJsonAsync(userId, "/wallets");
        Assert.Equal(["Card"], wallets.EnumerateArray().Select(w => w.GetProperty("name").GetString()));
        Assert.Equal(1000m, (await api.GetJsonAsync(userId, "/wallets/total")).GetProperty("total").GetDecimal());
        Assert.True(await api.QueryDbAsync(db => db.AuditLog.AnyAsync(a => a.EntityId == cash && a.Action == AuditActions.WalletDeleted)));
    }

    [Fact]
    public async Task DeletedWalletsName_CanBeUsedAgain()
    {
        var userId = await api.CreateUserAsync();
        var cash = await api.CreateWalletAsync(userId, "Cash");
        await Delete(userId, cash);

        await api.CreateWalletAsync(userId, "Cash");
    }

    // --- Check 2: Card with 3 operations ------------------------------------------------------------------------

    [Fact]
    public async Task CardWith3Operations_IsRefusedWithTheCount_AndStays()
    {
        var userId = await api.CreateUserAsync();
        var card = await api.CreateWalletAsync(userId, "Card", "RUB", 1000);
        await api.AddExpenseAsync(userId, card, 10);
        await api.AddExpenseAsync(userId, card, 20);
        await api.AddIncomeAsync(userId, card, 30);

        var response = await Delete(userId, card);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("3 operations", (await response.JsonAsync()).GetProperty("title").GetString());
        Assert.True(await ExistsAsync(card));
    }

    // --- Check 3: a wallet that only received a transfer ---------------------------------------------------------

    [Fact]
    public async Task WalletThatOnlyReceivedATransfer_HasOperations()
    {
        var userId = await api.CreateUserAsync();
        var card = await api.CreateWalletAsync(userId, "Card", "RUB", 1000);
        var cash = await api.CreateWalletAsync(userId, "Cash");
        await api.AddTransferAsync(userId, card, cash, 100);

        var response = await Delete(userId, cash);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("1 operation", (await response.JsonAsync()).GetProperty("title").GetString());
        Assert.True(await ExistsAsync(cash));
    }

    // --- Check 4: another user's wallet ---------------------------------------------------------------------------

    [Fact]
    public async Task WalletOfAnotherUser_IsNotFound()
    {
        var owner = await api.CreateUserAsync();
        var cash = await api.CreateWalletAsync(owner, "Cash");

        var response = await Delete(await api.CreateUserAsync(), cash);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Wallet not found.", (await response.JsonAsync()).GetProperty("title").GetString());
        Assert.True(await ExistsAsync(cash));
    }

    [Fact]
    public async Task DeletingTwice_IsNotFoundTheSecondTime()
    {
        var userId = await api.CreateUserAsync();
        var cash = await api.CreateWalletAsync(userId, "Cash");
        await Delete(userId, cash);

        Assert.Equal(HttpStatusCode.NotFound, (await Delete(userId, cash)).StatusCode);
    }

    [Fact]
    public async Task WithoutLogin_IsNotAuthorized() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.SendAsync(HttpMethod.Delete, null, "/wallets/11000001")).StatusCode);

    private Task<HttpResponseMessage> Delete(int userId, int walletId) =>
        api.SendAsync(HttpMethod.Delete, userId, $"/wallets/{walletId}");

    private Task<bool> ExistsAsync(int walletId) => api.QueryDbAsync(db => db.Wallets.AnyAsync(w => w.Id == walletId));
}
