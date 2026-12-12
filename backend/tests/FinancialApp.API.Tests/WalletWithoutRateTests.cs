using System.Net;
using System.Text.Json;

namespace FinancialApp.API.Tests;

/// <summary>GET /wallets/total when a wallet's currency has no rate (T3FIN-170), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class WalletWithoutRateTests(ApiFactory api)
{
    private const string Url = "/wallets/total";

    // --- Check 1: no total, the wallet is named ------------------------------------------------------

    [Fact]
    public async Task WalletInACurrencyWithoutRate_NoTotal_AndTheWalletIsNamed()
    {
        await api.UseSimpleRatesAsync(); // no rate for IDR
        var userId = await UserAsync();
        var idr = await api.CreateWalletAsync(userId, "Bali", "IDR", 50000);

        var response = await api.SendAsync(HttpMethod.Get, userId, Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.JsonAsync();
        Assert.Equal(JsonValueKind.Null, json.GetProperty("total").ValueKind);
        var wallet = Assert.Single(json.GetProperty("notConverted").EnumerateArray());
        Assert.Equal(idr, wallet.GetProperty("id").GetInt32());
        Assert.Equal("Bali", wallet.GetProperty("name").GetString());
        Assert.Equal("IDR", wallet.GetProperty("currency").GetString());
        Assert.Contains("Bali", json.GetProperty("message").GetString());
    }

    [Fact]
    public async Task WalletWithBalance0_IsNamedToo()
    {
        await api.UseSimpleRatesAsync();
        var userId = await UserAsync();
        await api.CreateWalletAsync(userId, "Empty", "IDR", 0);

        var json = await api.GetJsonAsync(userId, Url);

        Assert.Equal(JsonValueKind.Null, json.GetProperty("total").ValueKind);
        Assert.Equal("Empty", json.GetProperty("notConverted")[0].GetProperty("name").GetString());
    }

    // --- Check 2: the rate is added -------------------------------------------------------------------

    [Fact]
    public async Task RateIsAdded_TheTotalAppears()
    {
        await api.UseSimpleRatesAsync(rubPerEur: 100m);
        var userId = await UserAsync();
        await api.CreateWalletAsync(userId, "Bali", "IDR", 20000);
        Assert.Equal(JsonValueKind.Null, (await api.GetJsonAsync(userId, Url)).GetProperty("total").ValueKind);

        await api.SaveRatesAsync(TestData.Today, new Dictionary<string, decimal> { ["IDR"] = 20000m });

        var json = await api.GetJsonAsync(userId, Url);
        Assert.Equal(10000m + 100m, json.GetProperty("total").GetDecimal()); // 20 000 IDR = 1 USD = 100 RUB
        Assert.Empty(json.GetProperty("notConverted").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("message").ValueKind);
    }

    // --- Check 3: never a total without the wallet --------------------------------------------------------

    [Fact]
    public async Task NeverATotalThatLeavesTheWalletOut()
    {
        await api.UseSimpleRatesAsync();
        var userId = await UserAsync();
        await api.CreateWalletAsync(userId, "Bali", "IDR", 1);
        await api.CreateWalletAsync(userId, "Bali 2", "IDR", 2);

        var json = await api.GetJsonAsync(userId, Url);

        Assert.Equal(JsonValueKind.Null, json.GetProperty("total").ValueKind);
        Assert.Equal(["Bali", "Bali 2"], json.GetProperty("notConverted").EnumerateArray().Select(w => w.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task PrimaryCurrencyWithoutRate_NamesEveryOtherWallet()
    {
        await api.UseSimpleRatesAsync();
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "IDR");
        await api.CreateWalletAsync(userId, "Rubles", "RUB", 100);
        await api.CreateWalletAsync(userId, "Rupiah", "IDR", 100);

        var json = await api.GetJsonAsync(userId, Url);

        Assert.Equal(JsonValueKind.Null, json.GetProperty("total").ValueKind);
        Assert.Equal("Rubles", Assert.Single(json.GetProperty("notConverted").EnumerateArray()).GetProperty("name").GetString());
    }

    private async Task<int> UserAsync()
    {
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        await api.CreateWalletAsync(userId, "Rubles", "RUB", 10000);
        return userId;
    }
}
