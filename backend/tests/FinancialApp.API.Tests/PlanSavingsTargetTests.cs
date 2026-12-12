using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.API.Tests;

/// <summary>The savings target and the amount available to spend (T3FIN-202), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class PlanSavingsTargetTests(ApiFactory api)
{
    private static string PlanUrl => $"/plans/{TestData.ThisMonth}";

    // --- Check 1: 50 000 expected, 10 000 target ---------------------------------------------------------

    [Fact]
    public async Task Expected50000_Target10000_40000ToSpend()
    {
        var userId = await UserWithExpectedIncomeAsync(50000);

        var response = await SetTarget(userId, "10000");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.JsonAsync();
        Assert.Equal(10000m, json.GetProperty("savingsTarget").GetDecimal());
        Assert.Equal(40000m, json.GetProperty("availableToSpend").GetDecimal());
        Assert.Equal(40000m, (await api.GetJsonAsync(userId, PlanUrl)).GetProperty("availableToSpend").GetDecimal());
    }

    [Fact]
    public async Task NoTarget_TheWholeExpectedIncomeIsAvailable()
    {
        var userId = await UserWithExpectedIncomeAsync(50000);

        var json = await api.GetJsonAsync(userId, PlanUrl);

        Assert.Equal(JsonValueKind.Null, json.GetProperty("savingsTarget").ValueKind);
        Assert.Equal(50000m, json.GetProperty("availableToSpend").GetDecimal());
    }

    // --- Check 2: exactly the expected income ----------------------------------------------------------------

    [Fact]
    public async Task TargetOfExactly50000_IsSaved_And0IsLeft()
    {
        var userId = await UserWithExpectedIncomeAsync(50000);

        var json = await (await SetTarget(userId, "50000")).JsonAsync();

        Assert.Equal(50000m, json.GetProperty("savingsTarget").GetDecimal());
        Assert.Equal(0m, json.GetProperty("availableToSpend").GetDecimal());
    }

    // --- Check 3: above the expected income -------------------------------------------------------------------

    [Fact]
    public async Task Target60000_IsNotSaved_AndTheAnswerSaysItIsAboveTheExpectedIncome()
    {
        var userId = await UserWithExpectedIncomeAsync(50000);
        await SetTarget(userId, "10000");

        var response = await SetTarget(userId, "60000");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var message = (await response.JsonAsync()).GetProperty("errors").GetProperty("amount")[0].GetString();
        Assert.Contains("higher than the expected income", message);
        Assert.Equal(10000m, await api.QueryDbAsync(db => db.Plans.Where(p => p.UserId == userId).Select(p => p.SavingsTarget).SingleAsync()));
    }

    [Fact]
    public async Task WholePlan_ChecksTheTargetAgainstTheExpectedIncomeItSends()
    {
        var userId = await UserWithExpectedIncomeAsync(50000);
        var salary = await api.QueryDbAsync(db => db.Categories.Where(c => c.UserId == userId).Select(c => c.Id).SingleAsync());

        var refused = await api.SendAsync(HttpMethod.Put, userId, PlanUrl,
            $$"""{ "expectedIncome": [{ "categoryId": {{salary}}, "amount": 20000 }], "savingsTarget": 30000 }""");
        var saved = await api.SendAsync(HttpMethod.Put, userId, PlanUrl,
            $$"""{ "expectedIncome": [{ "categoryId": {{salary}}, "amount": 70000 }], "savingsTarget": 60000 }""");

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.True((await refused.JsonAsync()).GetProperty("errors").TryGetProperty("savingsTarget", out _));
        Assert.Equal(10000m, (await saved.JsonAsync()).GetProperty("availableToSpend").GetDecimal());
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("1.001")]
    public async Task WrongTarget_IsAnErrorNamingTheField(string amount)
    {
        var userId = await UserWithExpectedIncomeAsync(50000);

        var response = await SetTarget(userId, amount);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty("amount", out _));
    }

    [Fact]
    public async Task Null_ClearsTheTarget()
    {
        var userId = await UserWithExpectedIncomeAsync(50000);
        await SetTarget(userId, "10000");

        var json = await (await SetTarget(userId, "null")).JsonAsync();

        Assert.Equal(JsonValueKind.Null, json.GetProperty("savingsTarget").ValueKind);
        Assert.Equal(50000m, json.GetProperty("availableToSpend").GetDecimal());
    }

    // --- Check 4: no login -------------------------------------------------------------------------------------

    [Fact]
    public async Task WithoutLogin_IsNotAuthorized() =>
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await api.SendAsync(HttpMethod.Put, null, $"{PlanUrl}/savings-target", """{ "amount": 1 }""")).StatusCode);

    private async Task<int> UserWithExpectedIncomeAsync(decimal expected)
    {
        await api.UseSimpleRatesAsync();
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        var salary = await api.CreateCategoryAsync(userId, "Salary", "income");
        (await api.SendAsync(HttpMethod.Put, userId, $"{PlanUrl}/expected-income/{salary}", $$"""{ "amount": {{expected}} }""")).EnsureSuccessStatusCode();
        return userId;
    }

    private Task<HttpResponseMessage> SetTarget(int userId, string amount) =>
        api.SendAsync(HttpMethod.Put, userId, $"{PlanUrl}/savings-target", $$"""{ "amount": {{amount}} }""");
}
