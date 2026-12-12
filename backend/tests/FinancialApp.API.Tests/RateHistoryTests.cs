using System.Net;
using System.Text.Json;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.API.Tests;

/// <summary>GET /exchange-rates/history (T3FIN-195), one test per check. Rates are per 1 USD, like the nightly job saves them.</summary>
[Collection(ApiCollection.Name)]
public class RateHistoryTests(ApiFactory api)
{
    private static readonly DateOnly Day1 = new(2026, 11, 1);

    // --- Check 1: 5 days, newest first -------------------------------------------------------------------

    [Fact]
    public async Task FiveDays_OneRatePerDay_NewestFirst()
    {
        var userId = await FiveDaysAsync();

        var json = await api.GetJsonAsync(userId, "/exchange-rates/history?from=EUR&to=RUB&start=2026-11-01&end=2026-11-05");

        var rates = json.GetProperty("rates").EnumerateArray().ToList();
        Assert.Equal(["2026-11-05", "2026-11-04", "2026-11-03", "2026-11-02", "2026-11-01"],
            rates.Select(r => r.GetProperty("date").GetString()));
        Assert.Equal([104m, 103m, 102m, 101m, 100m], rates.Select(r => r.GetProperty("rate").GetDecimal()));
        Assert.Equal(("EUR", "RUB"), (json.GetProperty("from").GetString(), json.GetProperty("to").GetString()));
    }

    // --- Check 2: the same as the exchange_rates table --------------------------------------------------------

    [Fact]
    public async Task OneDay_IsTheSameAsTheTable()
    {
        var userId = await FiveDaysAsync();

        var json = await api.GetJsonAsync(userId, "/exchange-rates/history?from=USD&to=RUB&start=2026-11-03&end=2026-11-03");

        var table = await api.QueryDbAsync(db => db.ExchangeRates
            .Where(r => r.CurrencyCode == "RUB" && r.RateDate == Day1.AddDays(2)).Select(r => r.Rate).SingleAsync());
        Assert.Equal(table, Assert.Single(json.GetProperty("rates").EnumerateArray()).GetProperty("rate").GetDecimal());
    }

    // --- Check 3: no direct pair, the same as the conversion preview ---------------------------------------------

    [Fact]
    public async Task NoDirectPair_IsCalculatedLikeTheConversionPreview()
    {
        await api.ClearRatesAsync();
        var userId = await api.CreateUserAsync();
        await api.SaveRatesAsync(TestData.Today, new Dictionary<string, decimal> { ["USD"] = 1m, ["GBP"] = 0.79123456m, ["IDR"] = 15876.5m });

        var history = await api.GetJsonAsync(userId, $"/exchange-rates/history?from=GBP&to=IDR&start={TestData.Today:yyyy-MM-dd}&end={TestData.Today:yyyy-MM-dd}");
        var preview = await api.GetJsonAsync(userId, "/exchange-rates/convert?from=GBP&to=IDR&amount=1");

        Assert.Equal(preview.GetProperty("rate").GetDecimal(), history.GetProperty("rates")[0].GetProperty("rate").GetDecimal());
    }

    [Fact]
    public async Task NoDates_AreThe30DaysUpToToday()
    {
        await api.ClearRatesAsync();
        var userId = await api.CreateUserAsync();
        await api.SaveRatesAsync(TestData.Today, new Dictionary<string, decimal> { ["EUR"] = 1m, ["RUB"] = 100m });
        await api.SaveRatesAsync(TestData.Today.AddDays(-29), new Dictionary<string, decimal> { ["EUR"] = 1m, ["RUB"] = 90m });
        await api.SaveRatesAsync(TestData.Today.AddDays(-30), new Dictionary<string, decimal> { ["EUR"] = 1m, ["RUB"] = 80m });

        var json = await api.GetJsonAsync(userId, "/exchange-rates/history?from=EUR&to=RUB");

        Assert.Equal([100m, 90m], json.GetProperty("rates").EnumerateArray().Select(r => r.GetProperty("rate").GetDecimal()));
        Assert.Equal(TestData.Today.AddDays(-29).ToString("yyyy-MM-dd"), json.GetProperty("start").GetString());
    }

    // --- Check 4: from equal to to ------------------------------------------------------------------------------

    [Fact]
    public async Task FromEqualToTo_IsAnErrorNamingTheField()
    {
        var userId = await api.CreateUserAsync();

        var response = await api.SendAsync(HttpMethod.Get, userId, "/exchange-rates/history?from=RUB&to=rub");

        await AssertFieldErrorAsync(response, "to");
    }

    // --- Check 5: a currency not in the list ---------------------------------------------------------------------

    [Theory]
    [InlineData("from=XYZ&to=RUB", "from")]
    [InlineData("from=EUR&to=XYZ", "to")]
    [InlineData("to=RUB", "from")]
    [InlineData("from=EUR&to=RUB&start=abc", "start")]
    public async Task WrongParameter_IsAnErrorNamingTheField(string query, string field)
    {
        var userId = await api.CreateUserAsync();

        await AssertFieldErrorAsync(await api.SendAsync(HttpMethod.Get, userId, $"/exchange-rates/history?{query}"), field);
    }

    // --- Check 6: no login -----------------------------------------------------------------------------------------

    [Fact]
    public async Task WithoutLogin_IsNotAuthorized() =>
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await api.SendAsync(HttpMethod.Get, null, "/exchange-rates/history?from=EUR&to=RUB")).StatusCode);

    /// <summary>USD = 1, EUR = 1 and RUB = 100 + day number, so EUR → RUB is 100, 101, ... 104.</summary>
    private async Task<int> FiveDaysAsync()
    {
        await api.ClearRatesAsync();
        for (var i = 0; i < 5; i++)
            await api.SaveRatesAsync(Day1.AddDays(i), new Dictionary<string, decimal> { ["USD"] = 1m, ["EUR"] = 1m, ["RUB"] = 100m + i });
        return await api.CreateUserAsync();
    }

    private static async Task AssertFieldErrorAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty(field, out _));
    }
}
