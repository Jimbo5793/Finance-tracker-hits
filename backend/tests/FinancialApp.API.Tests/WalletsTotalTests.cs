using System.Net;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.API.Tests;

/// <summary>GET /wallets/total (T3FIN-169), one test per check. Rates are per 1 USD, as the nightly job saves them.</summary>
[Collection(ApiCollection.Name)]
public class WalletsTotalTests(ApiFactory api)
{
    private const string Url = "/wallets/total";

    // --- Check 1: 10 000 RUB + 100 EUR at 100 -------------------------------------------------------

    [Fact]
    public async Task RubAndEurWallets_TotalIs20000Rub()
    {
        await api.UseSimpleRatesAsync(rubPerEur: 100m);
        var userId = await UserWithRubAndEurAsync();

        var json = await api.GetJsonAsync(userId, Url);

        Assert.Equal("RUB", json.GetProperty("currency").GetString());
        Assert.Equal(20000m, json.GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task Total_UsesTheBalances_NotTheStartingBalances()
    {
        await api.UseSimpleRatesAsync(rubPerEur: 100m);
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        var rub = await api.CreateWalletAsync(userId, "Rubles", "RUB", 10000);
        var eur = await api.CreateWalletAsync(userId, "Euro", "EUR", 100);
        await api.AddExpenseAsync(userId, rub, 500);
        await api.AddExpenseAsync(userId, eur, 10);

        var json = await api.GetJsonAsync(userId, Url);

        Assert.Equal(9500m + 9000m, json.GetProperty("total").GetDecimal());
    }

    // --- Check 2: the rate changes to 110 ----------------------------------------------------------------

    [Fact]
    public async Task RateChangesTo110_TotalIs21000_AndOldOperationsKeepTheirAmounts()
    {
        await api.UseSimpleRatesAsync(rubPerEur: 100m);
        var userId = await UserWithRubAndEurAsync();
        var eurWallet = await api.QueryDbAsync(db => db.Wallets.Where(w => w.UserId == userId && w.CurrencyCode == "EUR").Select(w => w.Id).SingleAsync());
        var expense = await api.AddExpenseAsync(userId, eurWallet, 10);
        Assert.Equal(19000m, (await api.GetJsonAsync(userId, Url)).GetProperty("total").GetDecimal());

        await api.SaveRatesAsync(TestData.Today, new Dictionary<string, decimal> { ["USD"] = 1m, ["EUR"] = 1m, ["RUB"] = 110m });

        Assert.Equal(10000m + 90m * 110m, (await api.GetJsonAsync(userId, Url)).GetProperty("total").GetDecimal());
        var saved = await api.QueryDbAsync(db => db.Operations.AsNoTracking().SingleAsync(o => o.Id == expense));
        Assert.Equal(10m, saved.Amount);
        Assert.Null(saved.ToAmount);
    }

    [Fact]
    public async Task NoRateToday_UsesTheNewestSavedDay()
    {
        await api.ClearRatesAsync();
        await api.SaveRatesAsync(TestData.Today.AddDays(-3), new Dictionary<string, decimal> { ["USD"] = 1m, ["EUR"] = 1m, ["RUB"] = 90m });
        await api.SaveRatesAsync(TestData.Today.AddDays(-1), new Dictionary<string, decimal> { ["USD"] = 1m, ["EUR"] = 1m, ["RUB"] = 100m });
        var userId = await UserWithRubAndEurAsync();

        Assert.Equal(20000m, (await api.GetJsonAsync(userId, Url)).GetProperty("total").GetDecimal());
    }

    // --- Check 3: no wallets -------------------------------------------------------------------------------

    [Fact]
    public async Task AllWalletsDeleted_TotalIs0InThePrimaryCurrency()
    {
        await api.UseSimpleRatesAsync();
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "EUR");
        await api.CreateWalletAsync(userId, "Cash", "RUB", 500);
        await api.QueryDbAsync(db => db.Wallets.Where(w => w.UserId == userId).ExecuteDeleteAsync());

        var response = await api.SendAsync(HttpMethod.Get, userId, Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.JsonAsync();
        Assert.Equal("EUR", json.GetProperty("currency").GetString());
        Assert.Equal(0m, json.GetProperty("total").GetDecimal());
    }

    // --- Check 4: only the user's own wallets ----------------------------------------------------------------

    [Fact]
    public async Task AnotherUser_OnlyTheirOwnWalletsCount()
    {
        await api.UseSimpleRatesAsync(rubPerEur: 100m);
        await UserWithRubAndEurAsync();
        var other = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(other, "RUB");
        await api.CreateWalletAsync(other, "Mine", "RUB", 250);

        Assert.Equal(250m, (await api.GetJsonAsync(other, Url)).GetProperty("total").GetDecimal());
    }

    // --- Check 5: no login ------------------------------------------------------------------------------------

    [Fact]
    public async Task WithoutLogin_IsNotAuthorized() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.SendAsync(HttpMethod.Get, null, Url)).StatusCode);

    // --- No primary currency ------------------------------------------------------------------------------------

    [Fact]
    public async Task NoPrimaryCurrency_IsRefusedWithTheReason()
    {
        var userId = await api.CreateUserAsync();
        await api.CreateWalletAsync(userId, "Cash", "RUB", 500);

        var response = await api.SendAsync(HttpMethod.Get, userId, Url);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("primary currency", (await response.JsonAsync()).GetProperty("title").GetString());
    }

    private async Task<int> UserWithRubAndEurAsync()
    {
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        await api.CreateWalletAsync(userId, "Rubles", "RUB", 10000);
        await api.CreateWalletAsync(userId, "Euro", "EUR", 100);
        return userId;
    }
}
