using System.Net;
using System.Text.Json;
using FinancialApp.BLL.Services;
using FinancialApp.DB.Entities;

namespace FinancialApp.API.Tests;

/// <summary>GET /plans and GET /plans/{month}: the plan, spending and result of a month (T3FIN-216), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class PlansListTests(ApiFactory api)
{
    private static DateOnly LastMonth => Months.FirstDay(TestData.Today).AddMonths(-1);

    // --- Check 1: the list of plans -------------------------------------------------------------------------

    [Fact]
    public async Task GetPlans_ListsEveryMonthWithAPlan_NewestFirst()
    {
        var u = await UserAsync();
        await InsertPlanAsync(u, new DateOnly(2026, 10, 1), 1000); // a closed month: the API refuses changes to it
        await PutLimitAsync(u, TestData.ThisMonth, 10000);
        await PutLimitAsync(u, "2027-01", 3000);

        var list = await api.GetJsonAsync(u.Id, "/plans");

        Assert.Equal(["2027-01", TestData.ThisMonth, "2026-10"], list.EnumerateArray().Select(p => p.GetProperty("month").GetString()));
        Assert.Equal(10000m, list[1].GetProperty("plannedSpending").GetDecimal());
    }

    [Fact]
    public async Task NoPlans_EmptyList()
    {
        var u = await UserAsync();

        Assert.Empty((await api.GetJsonAsync(u.Id, "/plans")).EnumerateArray());
    }

    // --- Check 2: a closed month with a plan -------------------------------------------------------------------

    [Fact]
    public async Task ClosedMonthWithPlan_HasThePlanTheSpendingAndTheResult()
    {
        var u = await UserAsync();
        var month = Months.ToText(LastMonth);
        await InsertPlanAsync(u, LastMonth, 10000);
        await api.InsertOperationAsync(u.Wallet, OperationTypes.Income, 50000, LastMonth.AddDays(1), u.Salary);
        await api.InsertOperationAsync(u.Wallet, OperationTypes.Expense, 7000, LastMonth.AddDays(2), u.Food);
        await api.InsertOperationAsync(u.Wallet, OperationTypes.Expense, 35000, LastMonth.AddDays(3));

        var json = await api.GetJsonAsync(u.Id, $"/plans/{month}");

        Assert.True(json.GetProperty("hasPlan").GetBoolean());
        var food = json.GetProperty("expenses").EnumerateArray().Single(e => e.GetProperty("name").GetString() == "Food");
        Assert.Equal((10000m, 7000m), (food.GetProperty("planned").GetDecimal(), food.GetProperty("spent").GetDecimal()));
        Assert.Equal(50000m, json.GetProperty("received").GetDecimal());
        Assert.Equal(42000m, json.GetProperty("spent").GetDecimal());
        Assert.Equal(8000m, json.GetProperty("result").GetDecimal());
    }

    // --- Check 3: a closed month without a plan ------------------------------------------------------------------

    [Fact]
    public async Task ClosedMonthWithoutPlan_PlanIsEmpty_SpendingAndResultAreThere()
    {
        var u = await UserAsync();
        await api.InsertOperationAsync(u.Wallet, OperationTypes.Income, 50000, LastMonth.AddDays(1), u.Salary);
        await api.InsertOperationAsync(u.Wallet, OperationTypes.Expense, 42000, LastMonth.AddDays(2), u.Food);

        var json = await api.GetJsonAsync(u.Id, $"/plans/{Months.ToText(LastMonth)}");

        Assert.False(json.GetProperty("hasPlan").GetBoolean());
        Assert.All(json.GetProperty("expenses").EnumerateArray(), e => Assert.Equal(JsonValueKind.Null, e.GetProperty("planned").ValueKind));
        Assert.Equal(JsonValueKind.Null, json.GetProperty("savingsTarget").ValueKind);
        Assert.Equal(42000m, json.GetProperty("spent").GetDecimal());
        Assert.Equal(8000m, json.GetProperty("result").GetDecimal());
    }

    // --- Check 4: another user -------------------------------------------------------------------------------------

    [Fact]
    public async Task AnotherUser_DoesNotSeeTheFirstUsersMonths()
    {
        var first = await UserAsync();
        await PutLimitAsync(first, TestData.ThisMonth, 10000);
        await api.AddExpenseAsync(first.Id, first.Wallet, 7000, first.Food);
        var other = await UserAsync();

        Assert.Empty((await api.GetJsonAsync(other.Id, "/plans")).EnumerateArray());
        var json = await api.GetJsonAsync(other.Id, $"/plans/{TestData.ThisMonth}");
        Assert.False(json.GetProperty("hasPlan").GetBoolean());
        Assert.Equal(0m, json.GetProperty("spent").GetDecimal());
        Assert.DoesNotContain(json.GetProperty("expenses").EnumerateArray(), e => e.GetProperty("categoryId").GetInt32() == first.Food);
    }

    // --- Check 5: no login ------------------------------------------------------------------------------------------

    [Fact]
    public async Task WithoutLogin_IsNotAuthorized()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.SendAsync(HttpMethod.Get, null, "/plans")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.SendAsync(HttpMethod.Get, null, $"/plans/{TestData.ThisMonth}")).StatusCode);
    }

    private record TestUser(int Id, int Wallet, int Food, int Salary);

    private async Task<TestUser> UserAsync()
    {
        await api.UseSimpleRatesAsync();
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        return new TestUser(userId,
            await api.CreateWalletAsync(userId, "Card", "RUB", 100000),
            await api.CreateCategoryAsync(userId, "Food"),
            await api.CreateCategoryAsync(userId, "Salary", "income"));
    }

    private Task InsertPlanAsync(TestUser u, DateOnly month, decimal foodLimit) => api.QueryDbAsync(db =>
    {
        db.Plans.Add(new Plan { UserId = u.Id, Month = month, Items = [new PlanItem { CategoryId = u.Food, Amount = foodLimit }] });
        return db.SaveChangesAsync();
    });

    private async Task PutLimitAsync(TestUser u, string month, decimal amount) =>
        (await api.SendAsync(HttpMethod.Put, u.Id, $"/plans/{month}/limits/{u.Food}", $$"""{ "amount": {{amount}} }""")).EnsureSuccessStatusCode();
}
