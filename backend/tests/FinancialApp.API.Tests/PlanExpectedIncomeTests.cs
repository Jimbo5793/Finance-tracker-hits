using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.API.Tests;

/// <summary>Expected income per income category and the total in the plan (T3FIN-186), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class PlanExpectedIncomeTests(ApiFactory api)
{
    private static string PlanUrl => $"/plans/{TestData.ThisMonth}";

    // --- Check 1: Salary 50 000 ------------------------------------------------------------------------

    [Fact]
    public async Task Salary50000_PlanShowsSalaryAndTheTotal()
    {
        var (userId, salary) = await UserAsync();

        var response = await SetExpected(userId, salary, "50000");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.JsonAsync();
        Assert.Equal(50000m, Expected(json, "Salary"));
        Assert.Equal(50000m, json.GetProperty("expectedIncome").GetDecimal());
        Assert.Equal(50000m, (await api.GetJsonAsync(userId, PlanUrl)).GetProperty("expectedIncome").GetDecimal());
    }

    // --- Check 2: a second income category ------------------------------------------------------------------

    [Fact]
    public async Task SecondIncomeCategoryWith10000_TotalIs60000()
    {
        var (userId, salary) = await UserAsync();
        var bonus = await api.CreateCategoryAsync(userId, "Bonus", "income");
        await SetExpected(userId, salary, "50000");

        var json = await (await SetExpected(userId, bonus, "10000")).JsonAsync();

        Assert.Equal(60000m, json.GetProperty("expectedIncome").GetDecimal());
        Assert.Equal(10000m, Expected(json, "Bonus"));
    }

    [Fact]
    public async Task IncomeCategoryWithoutExpectedIncome_IsEmpty_AndNotInTheTotal()
    {
        var (userId, salary) = await UserAsync();
        await api.CreateCategoryAsync(userId, "Gifts", "income");
        await SetExpected(userId, salary, "50000");

        var json = await api.GetJsonAsync(userId, PlanUrl);

        Assert.Equal(JsonValueKind.Null, Income(json, "Gifts").GetProperty("expected").ValueKind);
        Assert.Equal(50000m, json.GetProperty("expectedIncome").GetDecimal());
    }

    [Fact]
    public async Task WholePlan_CanSetTheExpectedIncome_AndKeepsTheLimits()
    {
        var (userId, salary) = await UserAsync();
        var food = await api.CreateCategoryAsync(userId, "Food");
        await api.SendAsync(HttpMethod.Put, userId, $"{PlanUrl}/limits/{food}", """{ "amount": 10000 }""");

        var json = await (await api.SendAsync(HttpMethod.Put, userId, PlanUrl,
            $$"""{ "expectedIncome": [{ "categoryId": {{salary}}, "amount": 50000 }] }""")).JsonAsync();

        Assert.Equal(50000m, json.GetProperty("expectedIncome").GetDecimal());
        Assert.Equal(10000m, json.GetProperty("expenses")[0].GetProperty("planned").GetDecimal());
    }

    // --- Check 3: an expense category -----------------------------------------------------------------------

    [Fact]
    public async Task ExpenseCategory_IsAnErrorNamingTheField()
    {
        var (userId, _) = await UserAsync();
        var food = await api.CreateCategoryAsync(userId, "Food");

        var response = await SetExpected(userId, food, "1000");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty("categoryId", out _));
        Assert.False(await api.QueryDbAsync(db => db.PlanItems.AnyAsync(i => i.CategoryId == food)));
    }

    [Fact]
    public async Task ExpenseCategoryInTheWholePlan_NamesTheItem()
    {
        var (userId, _) = await UserAsync();
        var food = await api.CreateCategoryAsync(userId, "Food");

        var response = await api.SendAsync(HttpMethod.Put, userId, PlanUrl,
            $$"""{ "expectedIncome": [{ "categoryId": {{food}}, "amount": 1000 }] }""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty("expectedIncome[0].categoryId", out _));
    }

    // --- Check 4: -100 -------------------------------------------------------------------------------------------

    [Fact]
    public async Task Minus100_IsAnErrorNamingTheField_AndNothingIsSaved()
    {
        var (userId, salary) = await UserAsync();

        var response = await SetExpected(userId, salary, "-100");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty("amount", out _));
        Assert.False(await api.QueryDbAsync(db => db.Plans.AnyAsync(p => p.UserId == userId)));
    }

    // --- Check 5: no login ---------------------------------------------------------------------------------------

    [Fact]
    public async Task WithoutLogin_IsNotAuthorized() =>
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await api.SendAsync(HttpMethod.Put, null, $"{PlanUrl}/expected-income/12000001", """{ "amount": 1 }""")).StatusCode);

    [Fact]
    public async Task CategoryOfAnotherUser_IsNotFound()
    {
        var (_, othersSalary) = await UserAsync();
        var (userId, _) = await UserAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await SetExpected(userId, othersSalary, "1")).StatusCode);
    }

    private async Task<(int UserId, int Salary)> UserAsync()
    {
        await api.UseSimpleRatesAsync();
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        return (userId, await api.CreateCategoryAsync(userId, "Salary", "income"));
    }

    private Task<HttpResponseMessage> SetExpected(int userId, int categoryId, string amount) =>
        api.SendAsync(HttpMethod.Put, userId, $"{PlanUrl}/expected-income/{categoryId}", $$"""{ "amount": {{amount}} }""");

    private static JsonElement Income(JsonElement plan, string name) =>
        plan.GetProperty("income").EnumerateArray().Single(e => e.GetProperty("name").GetString() == name);

    private static decimal Expected(JsonElement plan, string name) => Income(plan, name).GetProperty("expected").GetDecimal();
}
