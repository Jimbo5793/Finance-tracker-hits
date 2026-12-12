using System.Net;
using System.Text.Json;

namespace FinancialApp.API.Tests;

/// <summary>The warning when the planned spending is above the available amount (T3FIN-203), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class PlanWarningTests(ApiFactory api)
{
    private static string PlanUrl => $"/plans/{TestData.ThisMonth}";

    // --- Check 1: 40 000 available, 45 000 planned -------------------------------------------------------

    [Fact]
    public async Task Available40000_Planned45000_SavedWithTheMessage()
    {
        var (userId, food, transport) = await UserWith40000AvailableAsync();
        await SetLimit(userId, food, 30000);

        var response = await SetLimit(userId, transport, 15000);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.JsonAsync();
        Assert.Equal(45000m, json.GetProperty("plannedSpending").GetDecimal());
        Assert.Equal("The planned spending is 5 000 RUB above what is available (40 000 RUB).", json.GetProperty("warning").GetString());
        Assert.Equal(15000m, json.GetProperty("expenses").EnumerateArray()
            .Single(e => e.GetProperty("name").GetString() == "Transport").GetProperty("planned").GetDecimal());
        Assert.Contains("5 000", (await api.GetJsonAsync(userId, PlanUrl)).GetProperty("warning").GetString());
    }

    [Fact]
    public async Task WholePlanAbove_IsSavedWithTheMessage()
    {
        var (userId, food, transport) = await UserWith40000AvailableAsync();

        var json = await (await api.SendAsync(HttpMethod.Put, userId, PlanUrl,
            $$"""{ "limits": [{ "categoryId": {{food}}, "amount": 40000 }, { "categoryId": {{transport}}, "amount": 5000 }] }""")).JsonAsync();

        Assert.Contains("5 000", json.GetProperty("warning").GetString());
    }

    // --- Check 2: 40 000 planned -----------------------------------------------------------------------------

    [Fact]
    public async Task Planned40000_NoMessage()
    {
        var (userId, food, transport) = await UserWith40000AvailableAsync();
        await SetLimit(userId, food, 30000);

        var json = await (await SetLimit(userId, transport, 10000)).JsonAsync();

        Assert.Equal(40000m, json.GetProperty("plannedSpending").GetDecimal());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("warning").ValueKind);
    }

    [Fact]
    public async Task WithoutExpectedIncome_NoMessage()
    {
        await api.UseSimpleRatesAsync();
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        var food = await api.CreateCategoryAsync(userId, "Food");

        var json = await (await SetLimit(userId, food, 10000)).JsonAsync();

        Assert.Equal(JsonValueKind.Null, json.GetProperty("warning").ValueKind);
    }

    private async Task<(int UserId, int Food, int Transport)> UserWith40000AvailableAsync()
    {
        await api.UseSimpleRatesAsync();
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        var salary = await api.CreateCategoryAsync(userId, "Salary", "income");
        (await api.SendAsync(HttpMethod.Put, userId, $"{PlanUrl}/expected-income/{salary}", """{ "amount": 50000 }""")).EnsureSuccessStatusCode();
        (await api.SendAsync(HttpMethod.Put, userId, $"{PlanUrl}/savings-target", """{ "amount": 10000 }""")).EnsureSuccessStatusCode();
        return (userId, await api.CreateCategoryAsync(userId, "Food"), await api.CreateCategoryAsync(userId, "Transport"));
    }

    private Task<HttpResponseMessage> SetLimit(int userId, int categoryId, decimal amount) =>
        api.SendAsync(HttpMethod.Put, userId, $"{PlanUrl}/limits/{categoryId}", $$"""{ "amount": {{amount}} }""");
}
