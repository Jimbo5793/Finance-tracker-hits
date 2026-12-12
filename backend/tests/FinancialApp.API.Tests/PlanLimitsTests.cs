using System.Net;
using System.Text.Json;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.API.Tests;

/// <summary>Setting and changing the limit of a category (T3FIN-181), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class PlanLimitsTests(ApiFactory api)
{
    private static string PlanUrl => $"/plans/{TestData.ThisMonth}";

    // --- Check 1: Food 10 000 --------------------------------------------------------------------------

    [Fact]
    public async Task SetFoodTo10000_TheAnswerShowsFood10000()
    {
        var (userId, food, _) = await UserAsync();

        var response = await SetLimit(userId, food, "10000");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.JsonAsync();
        Assert.True(json.GetProperty("hasPlan").GetBoolean());
        Assert.Equal("RUB", json.GetProperty("currency").GetString());
        Assert.Equal(10000m, Planned(json, "Food"));
    }

    // --- Check 2: Food and Transport ---------------------------------------------------------------------

    [Fact]
    public async Task SetTransportToo_ThePlanHasBoth()
    {
        var (userId, food, transport) = await UserAsync();
        await SetLimit(userId, food, "10000");

        var json = await (await SetLimit(userId, transport, "5000")).JsonAsync();

        Assert.Equal(10000m, Planned(json, "Food"));
        Assert.Equal(5000m, Planned(json, "Transport"));
        var get = await api.GetJsonAsync(userId, PlanUrl);
        Assert.Equal(10000m, Planned(get, "Food"));
        Assert.Equal(5000m, Planned(get, "Transport"));
    }

    [Fact]
    public async Task SetFoodAgain_ChangesTheLimit_WithoutASecondRow()
    {
        var (userId, food, _) = await UserAsync();
        await SetLimit(userId, food, "10000");

        var json = await (await SetLimit(userId, food, "8000")).JsonAsync();

        Assert.Equal(8000m, Planned(json, "Food"));
        Assert.Equal(1, await api.QueryDbAsync(db => db.PlanItems.CountAsync(i => i.CategoryId == food)));
        Assert.Equal(1, await api.QueryDbAsync(db => db.Plans.CountAsync(p => p.UserId == userId)));
    }

    // --- Check 3: -100 -------------------------------------------------------------------------------------

    [Theory]
    [InlineData("-100")]
    [InlineData("10.555")]
    [InlineData("\"abc\"")]
    public async Task WrongAmount_IsAnErrorNamingTheField_AndNothingIsSaved(string amount)
    {
        var (userId, food, _) = await UserAsync();
        await SetLimit(userId, food, "10000");

        var response = await SetLimit(userId, food, amount);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty("amount", out _));
        Assert.Equal(10000m, Planned(await api.GetJsonAsync(userId, PlanUrl), "Food"));
    }

    [Fact]
    public async Task NegativeAmountOnAMonthWithoutPlan_CreatesNoPlan()
    {
        var (userId, food, _) = await UserAsync();

        await SetLimit(userId, food, "-100");

        Assert.False(await api.QueryDbAsync(db => db.Plans.AnyAsync(p => p.UserId == userId)));
    }

    // --- Check 4: 0 -------------------------------------------------------------------------------------------

    [Fact]
    public async Task Zero_IsSavedAs0()
    {
        var (userId, food, _) = await UserAsync();

        var json = await (await SetLimit(userId, food, "0")).JsonAsync();

        Assert.Equal(0m, Planned(json, "Food"));
        Assert.Equal(0m, await api.QueryDbAsync(db => db.PlanItems.Where(i => i.CategoryId == food).Select(i => i.Amount).SingleAsync()));
    }

    [Fact]
    public async Task Null_ClearsTheLimit()
    {
        var (userId, food, _) = await UserAsync();
        await SetLimit(userId, food, "10000");

        var json = await (await SetLimit(userId, food, "null")).JsonAsync();

        Assert.Equal(JsonValueKind.Null, Expense(json, "Food").GetProperty("planned").ValueKind);
    }

    // --- Check 5: a plan without any limit ----------------------------------------------------------------------

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "limits": [] }""")]
    public async Task FinishAPlanWithoutAnyLimit_ThePlanIsSaved_AndNoCategoryHasAnAmount(string body)
    {
        var (userId, _, _) = await UserAsync();

        var response = await api.SendAsync(HttpMethod.Put, userId, PlanUrl, body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.JsonAsync();
        Assert.True(json.GetProperty("hasPlan").GetBoolean());
        Assert.All(json.GetProperty("expenses").EnumerateArray(), e => Assert.Equal(JsonValueKind.Null, e.GetProperty("planned").ValueKind));
        Assert.True(await api.QueryDbAsync(db => db.Plans.AnyAsync(p => p.UserId == userId)));
    }

    [Fact]
    public async Task FinishAPlanWithLimits_ReplacesTheLimits()
    {
        var (userId, food, transport) = await UserAsync();
        await SetLimit(userId, food, "10000");

        var json = await (await api.SendAsync(HttpMethod.Put, userId, PlanUrl,
            $$"""{ "limits": [{ "categoryId": {{transport}}, "amount": 5000 }, { "categoryId": {{food}}, "amount": null }] }""")).JsonAsync();

        Assert.Equal(JsonValueKind.Null, Expense(json, "Food").GetProperty("planned").ValueKind);
        Assert.Equal(5000m, Planned(json, "Transport"));
    }

    [Fact]
    public async Task FinishAPlanWithAWrongItem_NamesTheItem_AndSavesNothing()
    {
        var (userId, food, transport) = await UserAsync();

        var response = await api.SendAsync(HttpMethod.Put, userId, PlanUrl,
            $$"""{ "limits": [{ "categoryId": {{food}}, "amount": 1 }, { "categoryId": {{transport}}, "amount": -5 }] }""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty("limits[1].amount", out _));
        Assert.False(await api.QueryDbAsync(db => db.Plans.AnyAsync(p => p.UserId == userId)));
    }

    // --- Check 6: another user's category -------------------------------------------------------------------------

    [Fact]
    public async Task CategoryOfAnotherUser_IsNotFound()
    {
        var (_, othersFood, _) = await UserAsync();
        var (userId, _, _) = await UserAsync();

        var response = await SetLimit(userId, othersFood, "10000");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Category not found.", (await response.JsonAsync()).GetProperty("title").GetString());
        Assert.False(await api.QueryDbAsync(db => db.PlanItems.AnyAsync(i => i.CategoryId == othersFood)));
    }

    [Fact]
    public async Task IncomeCategory_HasNoLimit()
    {
        var (userId, _, _) = await UserAsync();
        var salary = await api.CreateCategoryAsync(userId, "Salary", "income");

        var response = await SetLimit(userId, salary, "100");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty("categoryId", out _));
    }

    [Fact]
    public async Task WrongMonth_IsAnErrorNamingTheField()
    {
        var (userId, food, _) = await UserAsync();

        var response = await api.SendAsync(HttpMethod.Put, userId, $"/plans/abc/limits/{food}", """{ "amount": 1 }""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty("month", out _));
    }

    // --- Check 7: no login ------------------------------------------------------------------------------------------

    [Fact]
    public async Task WithoutLogin_IsNotAuthorized()
    {
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await api.SendAsync(HttpMethod.Put, null, $"{PlanUrl}/limits/12000001", """{ "amount": 1 }""")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.SendAsync(HttpMethod.Put, null, PlanUrl, "{}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.SendAsync(HttpMethod.Get, null, PlanUrl)).StatusCode);
    }

    [Fact]
    public async Task Change_IsWrittenToTheAuditLog()
    {
        var (userId, food, _) = await UserAsync();

        await SetLimit(userId, food, "10000");

        Assert.True(await api.QueryDbAsync(db => db.AuditLog.AnyAsync(a => a.UserId == userId && a.Action == AuditActions.PlanUpdated)));
    }

    private async Task<(int UserId, int Food, int Transport)> UserAsync()
    {
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        return (userId, await api.CreateCategoryAsync(userId, "Food"), await api.CreateCategoryAsync(userId, "Transport"));
    }

    private Task<HttpResponseMessage> SetLimit(int userId, int categoryId, string amount) =>
        api.SendAsync(HttpMethod.Put, userId, $"{PlanUrl}/limits/{categoryId}", $$"""{ "amount": {{amount}} }""");

    private static JsonElement Expense(JsonElement plan, string name) =>
        plan.GetProperty("expenses").EnumerateArray().Single(e => e.GetProperty("name").GetString() == name);

    private static decimal Planned(JsonElement plan, string name) => Expense(plan, name).GetProperty("planned").GetDecimal();
}
