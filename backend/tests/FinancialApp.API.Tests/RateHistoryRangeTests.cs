using System.Net;

namespace FinancialApp.API.Tests;

/// <summary>GET /exchange-rates/history: the range, days without a rate and the empty result (T3FIN-196), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class RateHistoryRangeTests(ApiFactory api)
{
    private static readonly DateOnly Day1 = new(2026, 11, 1);

    // --- Check 1: no saved rates in the range -----------------------------------------------------------

    [Fact]
    public async Task RangeWithoutSavedRates_IsAnEmptyList()
    {
        var userId = await WithRatesAsync(0, 1, 2);

        var response = await api.SendAsync(HttpMethod.Get, userId, "/exchange-rates/history?from=EUR&to=RUB&start=2025-01-01&end=2025-01-31");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty((await response.JsonAsync()).GetProperty("rates").EnumerateArray());
    }

    // --- Check 2: one day without rates ------------------------------------------------------------------

    [Fact]
    public async Task DayWithoutRates_IsLeftOut_TheOtherDaysAreThere()
    {
        var userId = await WithRatesAsync(0, 1, 3, 4); // nothing on the 3rd of November

        var json = await api.GetJsonAsync(userId, "/exchange-rates/history?from=EUR&to=RUB&start=2026-11-01&end=2026-11-05");

        Assert.Equal(["2026-11-05", "2026-11-04", "2026-11-02", "2026-11-01"],
            json.GetProperty("rates").EnumerateArray().Select(r => r.GetProperty("date").GetString()));
    }

    [Fact]
    public async Task DayWithARateForOnlyOneOfTheCurrencies_IsLeftOut()
    {
        var userId = await WithRatesAsync(0, 1);
        await api.SaveRatesAsync(Day1.AddDays(2), new Dictionary<string, decimal> { ["RUB"] = 100m });

        var json = await api.GetJsonAsync(userId, "/exchange-rates/history?from=EUR&to=RUB&start=2026-11-01&end=2026-11-03");

        Assert.Equal(2, json.GetProperty("rates").GetArrayLength());
    }

    // --- Check 3: start after end --------------------------------------------------------------------------

    [Fact]
    public async Task StartAfterEnd_IsAnErrorNamingTheField()
    {
        var userId = await WithRatesAsync(0);

        var response = await api.SendAsync(HttpMethod.Get, userId, "/exchange-rates/history?from=EUR&to=RUB&start=2026-11-05&end=2026-11-01");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty("start", out _));
    }

    [Fact]
    public async Task StartEqualToEnd_IsOneDay()
    {
        var userId = await WithRatesAsync(0, 1);

        var json = await api.GetJsonAsync(userId, "/exchange-rates/history?from=EUR&to=RUB&start=2026-11-02&end=2026-11-02");

        Assert.Equal(1, json.GetProperty("rates").GetArrayLength());
    }

    // --- Check 4: too long ------------------------------------------------------------------------------------

    [Fact]
    public async Task RangeOf367Days_IsAnError_366IsFine()
    {
        var userId = await WithRatesAsync(0);

        var tooLong = await api.SendAsync(HttpMethod.Get, userId, "/exchange-rates/history?from=EUR&to=RUB&start=2025-11-01&end=2026-11-02");
        var longest = await api.SendAsync(HttpMethod.Get, userId, "/exchange-rates/history?from=EUR&to=RUB&start=2025-11-02&end=2026-11-02");

        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Contains("366", (await tooLong.JsonAsync()).GetProperty("errors").GetProperty("end")[0].GetString());
        Assert.Equal(HttpStatusCode.OK, longest.StatusCode);
    }

    private async Task<int> WithRatesAsync(params int[] days)
    {
        await api.ClearRatesAsync();
        foreach (var day in days)
            await api.SaveRatesAsync(Day1.AddDays(day), new Dictionary<string, decimal> { ["USD"] = 1m, ["EUR"] = 1m, ["RUB"] = 100m });
        return await api.CreateUserAsync();
    }
}
