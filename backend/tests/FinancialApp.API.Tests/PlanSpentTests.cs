using System.Net;
using System.Text.Json;

namespace FinancialApp.API.Tests;

/// <summary>GET /plans/{month}: limit, spent and the difference per category (T3FIN-182), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class PlanSpentTests(ApiFactory api)
{
    private static string PlanUrl => $"/plans/{TestData.ThisMonth}";

    // --- Check 1: planned 10 000, spent 7 000 -----------------------------------------------------------

    [Fact]
    public async Task Planned10000_Spent7000()
    {
        var (userId, wallet, food) = await UserAsync();
        await SetLimit(userId, food, 10000);
        await api.AddExpenseAsync(userId, wallet, 4000, food);
        await api.AddExpenseAsync(userId, wallet, 3000, food);

        var e = Food(await api.GetJsonAsync(userId, PlanUrl));

        Assert.Equal(10000m, e.GetProperty("planned").GetDecimal());
        Assert.Equal(7000m, e.GetProperty("spent").GetDecimal());
        Assert.Equal(3000m, e.GetProperty("difference").GetDecimal());
        Assert.Equal(3000m, e.GetProperty("left").GetDecimal());
        Assert.Equal(0m, e.GetProperty("over").GetDecimal());
    }

    // --- Check 2: the plan changes to 6 000 ----------------------------------------------------------------

    [Fact]
    public async Task PlanChangesTo6000_Food1000OverThePlan()
    {
        var (userId, wallet, food) = await UserAsync();
        await SetLimit(userId, food, 10000);
        await api.AddExpenseAsync(userId, wallet, 7000, food);

        await SetLimit(userId, food, 6000);

        var e = Food(await api.GetJsonAsync(userId, PlanUrl));
        Assert.Equal(6000m, e.GetProperty("planned").GetDecimal());
        Assert.Equal(1000m, e.GetProperty("over").GetDecimal());
        Assert.Equal(-1000m, e.GetProperty("difference").GetDecimal());
        Assert.Equal(0m, e.GetProperty("left").GetDecimal());
    }

    // --- Check 3: no limit is empty, not 0 -------------------------------------------------------------------

    [Fact]
    public async Task CategoryWithoutLimit_PlannedIsEmpty_Not0()
    {
        var (userId, wallet, food) = await UserAsync();
        await api.AddExpenseAsync(userId, wallet, 1500, food);

        var e = Food(await api.GetJsonAsync(userId, PlanUrl));

        Assert.Equal(JsonValueKind.Null, e.GetProperty("planned").ValueKind);
        Assert.Equal(1500m, e.GetProperty("spent").GetDecimal());
        Assert.Equal(JsonValueKind.Null, e.GetProperty("difference").ValueKind);
        Assert.Equal(JsonValueKind.Null, e.GetProperty("left").ValueKind);
        Assert.Equal(JsonValueKind.Null, e.GetProperty("over").ValueKind);
    }

    [Fact]
    public async Task MonthWithoutPlan_ShowsTheSpending_WithHasPlanFalse()
    {
        var (userId, wallet, food) = await UserAsync();
        await api.AddExpenseAsync(userId, wallet, 1500, food);

        var json = await api.GetJsonAsync(userId, PlanUrl);

        Assert.False(json.GetProperty("hasPlan").GetBoolean());
        Assert.Equal(1500m, Food(json).GetProperty("spent").GetDecimal());
    }

    // --- Check 4: transfers and incomes are not spent ------------------------------------------------------------

    [Fact]
    public async Task TransferAndIncome_AreNotInTheSpentAmount()
    {
        var (userId, wallet, food) = await UserAsync();
        await SetLimit(userId, food, 10000);
        await api.AddExpenseAsync(userId, wallet, 7000, food);
        var cash = await api.CreateWalletAsync(userId, "Cash", "RUB", 0);

        await api.AddTransferAsync(userId, wallet, cash, 1000);
        await api.AddIncomeAsync(userId, wallet, 5000, await api.CreateCategoryAsync(userId, "Salary", "income"));

        Assert.Equal(7000m, Food(await api.GetJsonAsync(userId, PlanUrl)).GetProperty("spent").GetDecimal());
    }

    [Fact]
    public async Task SpendingInEur_IsConvertedToThePrimaryCurrency()
    {
        var (userId, _, food) = await UserAsync();
        var eur = await api.CreateWalletAsync(userId, "Euro", "EUR", 100);
        await api.AddExpenseAsync(userId, eur, 20, food);

        Assert.Equal(2000m, Food(await api.GetJsonAsync(userId, PlanUrl)).GetProperty("spent").GetDecimal());
    }

    [Fact]
    public async Task SpendingWithoutRate_ThePlanIsStillShown_WithANotice()
    {
        var (userId, _, food) = await UserAsync();
        await SetLimit(userId, food, 10000);
        var idr = await api.CreateWalletAsync(userId, "Bali", "IDR", 100000);
        await api.AddExpenseAsync(userId, idr, 5000, food);

        var response = await api.SendAsync(HttpMethod.Get, userId, PlanUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.JsonAsync();
        Assert.Equal(10000m, Food(json).GetProperty("planned").GetDecimal());
        Assert.Equal(JsonValueKind.Null, Food(json).GetProperty("spent").ValueKind);
        Assert.Contains("IDR", json.GetProperty("notice").GetString());
    }

    private async Task<(int UserId, int Wallet, int Food)> UserAsync()
    {
        await api.UseSimpleRatesAsync();
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        return (userId, await api.CreateWalletAsync(userId, "Card", "RUB", 100000), await api.CreateCategoryAsync(userId, "Food"));
    }

    private async Task SetLimit(int userId, int categoryId, decimal amount) =>
        (await api.SendAsync(HttpMethod.Put, userId, $"{PlanUrl}/limits/{categoryId}", $$"""{ "amount": {{amount}} }""")).EnsureSuccessStatusCode();

    private static JsonElement Food(JsonElement plan) =>
        plan.GetProperty("expenses").EnumerateArray().Single(e => e.GetProperty("name").GetString() == "Food");
}
