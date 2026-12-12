using System.Net;
using System.Text.Json;

namespace FinancialApp.API.Tests;

/// <summary>GET /plans/{month}: the plan against the actual amounts of the month (T3FIN-207), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class PlanVsActualTests(ApiFactory api)
{
    private static string PlanUrl => $"/plans/{TestData.ThisMonth}";

    // --- Check 1: 10 000 planned, 7 000 spent -------------------------------------------------------------

    [Fact]
    public async Task Planned10000_Spent7000_3000Left()
    {
        var u = await UserAsync();
        await Put(u.Id, $"limits/{u.Food}", 10000);
        await api.AddExpenseAsync(u.Id, u.Wallet, 7000, u.Food);

        var food = Row(await api.GetJsonAsync(u.Id, PlanUrl), "expenses", "Food");

        Assert.Equal((10000m, 7000m, 3000m, 0m),
            (food.GetProperty("planned").GetDecimal(), food.GetProperty("spent").GetDecimal(),
             food.GetProperty("left").GetDecimal(), food.GetProperty("over").GetDecimal()));
    }

    // --- Check 2: 12 000 spent ---------------------------------------------------------------------------------

    [Fact]
    public async Task Planned10000_Spent12000_2000Over()
    {
        var u = await UserAsync();
        await Put(u.Id, $"limits/{u.Food}", 10000);
        await api.AddExpenseAsync(u.Id, u.Wallet, 12000, u.Food);

        var food = Row(await api.GetJsonAsync(u.Id, PlanUrl), "expenses", "Food");

        Assert.Equal(2000m, food.GetProperty("over").GetDecimal());
        Assert.Equal(0m, food.GetProperty("left").GetDecimal());
    }

    // --- Check 3: spent without a plan ---------------------------------------------------------------------------

    [Fact]
    public async Task Transport1500SpentWithoutPlan_PlanIsEmpty_Not0()
    {
        var u = await UserAsync();
        await Put(u.Id, $"limits/{u.Food}", 10000);
        await api.AddExpenseAsync(u.Id, u.Wallet, 1500, u.Transport);

        var transport = Row(await api.GetJsonAsync(u.Id, PlanUrl), "expenses", "Transport");

        Assert.Equal(1500m, transport.GetProperty("spent").GetDecimal());
        Assert.Equal(JsonValueKind.Null, transport.GetProperty("planned").ValueKind);
    }

    // --- Check 4: income 48 000 of 50 000 ----------------------------------------------------------------------------

    [Fact]
    public async Task Expected50000_Received48000_2000LessThanExpected()
    {
        var u = await UserAsync();
        await Put(u.Id, $"expected-income/{u.Salary}", 50000);
        await api.AddIncomeAsync(u.Id, u.Wallet, 48000, u.Salary);

        var json = await api.GetJsonAsync(u.Id, PlanUrl);
        var salary = Row(json, "income", "Salary");

        Assert.Equal(50000m, salary.GetProperty("expected").GetDecimal());
        Assert.Equal(48000m, salary.GetProperty("received").GetDecimal());
        Assert.Equal(-2000m, salary.GetProperty("difference").GetDecimal());
        Assert.Equal(2000m, salary.GetProperty("lessThanExpected").GetDecimal());
        Assert.Equal(0m, salary.GetProperty("moreThanExpected").GetDecimal());
        Assert.Equal(48000m, json.GetProperty("received").GetDecimal());
    }

    [Fact]
    public async Task IncomeWithoutExpected_HasReceived_AndNoDifference()
    {
        var u = await UserAsync();
        await api.AddIncomeAsync(u.Id, u.Wallet, 3000, u.Salary);

        var salary = Row(await api.GetJsonAsync(u.Id, PlanUrl), "income", "Salary");

        Assert.Equal(3000m, salary.GetProperty("received").GetDecimal());
        Assert.Equal(JsonValueKind.Null, salary.GetProperty("expected").ValueKind);
        Assert.Equal(JsonValueKind.Null, salary.GetProperty("lessThanExpected").ValueKind);
    }

    // --- Check 5: transfers are neither spending nor income -------------------------------------------------------------

    [Fact]
    public async Task Transfers_AreNotCountedAsSpendingOrIncome()
    {
        var u = await UserAsync();
        await api.AddExpenseAsync(u.Id, u.Wallet, 7000, u.Food);
        await api.AddIncomeAsync(u.Id, u.Wallet, 48000, u.Salary);
        var cash = await api.CreateWalletAsync(u.Id, "Cash");

        await api.AddTransferAsync(u.Id, u.Wallet, cash, 1000);

        var json = await api.GetJsonAsync(u.Id, PlanUrl);
        Assert.Equal(7000m, json.GetProperty("spent").GetDecimal());
        Assert.Equal(48000m, json.GetProperty("received").GetDecimal());
        Assert.Equal(7000m, Row(json, "expenses", "Food").GetProperty("spent").GetDecimal());
    }

    // --- Check 6: no login ------------------------------------------------------------------------------------------------

    [Fact]
    public async Task WithoutLogin_IsNotAuthorized() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.SendAsync(HttpMethod.Get, null, PlanUrl)).StatusCode);

    private record TestUser(int Id, int Wallet, int Food, int Transport, int Salary);

    private async Task<TestUser> UserAsync()
    {
        await api.UseSimpleRatesAsync();
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        return new TestUser(userId,
            await api.CreateWalletAsync(userId, "Card", "RUB", 100000),
            await api.CreateCategoryAsync(userId, "Food"),
            await api.CreateCategoryAsync(userId, "Transport"),
            await api.CreateCategoryAsync(userId, "Salary", "income"));
    }

    private async Task Put(int userId, string path, decimal amount) =>
        (await api.SendAsync(HttpMethod.Put, userId, $"{PlanUrl}/{path}", $$"""{ "amount": {{amount}} }""")).EnsureSuccessStatusCode();

    private static JsonElement Row(JsonElement plan, string list, string name) =>
        plan.GetProperty(list).EnumerateArray().Single(e => e.GetProperty("name").GetString() == name);
}
