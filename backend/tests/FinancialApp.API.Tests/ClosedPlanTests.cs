using System.Net;
using FinancialApp.BLL.Services;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.API.Tests;

/// <summary>Refusing changes to the plan of a closed month (T3FIN-222), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class ClosedPlanTests(ApiFactory api)
{
    private static string LastMonth => Months.ToText(Months.FirstDay(TestData.Today).AddMonths(-1));

    // --- Check 1: a limit in a closed month ------------------------------------------------------------

    [Fact]
    public async Task LimitInAClosedMonth_IsRefusedWithTheReason_AndNothingChanges()
    {
        var u = await UserWithLastMonthsPlanAsync();
        var before = await SnapshotAsync(u.Id);

        var response = await api.SendAsync(HttpMethod.Put, u.Id, $"/plans/{LastMonth}/limits/{u.Food}", """{ "amount": 1 }""");

        await AssertRefusedAsync(response);
        Assert.Equal(before, await SnapshotAsync(u.Id));
    }

    [Fact]
    public async Task WholePlanOfAClosedMonth_IsRefused()
    {
        var u = await UserWithLastMonthsPlanAsync();

        await AssertRefusedAsync(await api.SendAsync(HttpMethod.Put, u.Id, $"/plans/{LastMonth}", "{}"));
    }

    [Fact]
    public async Task ClosedMonthWithoutPlan_GetsNoPlan()
    {
        var u = await UserWithLastMonthsPlanAsync();
        var older = Months.ToText(Months.FirstDay(TestData.Today).AddMonths(-3));

        await AssertRefusedAsync(await api.SendAsync(HttpMethod.Put, u.Id, $"/plans/{older}/limits/{u.Food}", """{ "amount": 1 }"""));

        Assert.Equal(1, await api.QueryDbAsync(db => db.Plans.CountAsync(p => p.UserId == u.Id)));
    }

    // --- Check 2: savings target and expected income -------------------------------------------------------

    [Fact]
    public async Task SavingsTargetOfAClosedMonth_IsRefused()
    {
        var u = await UserWithLastMonthsPlanAsync();
        var before = await SnapshotAsync(u.Id);

        await AssertRefusedAsync(await api.SendAsync(HttpMethod.Put, u.Id, $"/plans/{LastMonth}/savings-target", """{ "amount": 1 }"""));

        Assert.Equal(before, await SnapshotAsync(u.Id));
    }

    [Fact]
    public async Task ExpectedIncomeOfAClosedMonth_IsRefused()
    {
        var u = await UserWithLastMonthsPlanAsync();
        var before = await SnapshotAsync(u.Id);

        await AssertRefusedAsync(await api.SendAsync(HttpMethod.Put, u.Id, $"/plans/{LastMonth}/expected-income/{u.Salary}", """{ "amount": 1 }"""));

        Assert.Equal(before, await SnapshotAsync(u.Id));
    }

    [Fact]
    public async Task ClosedMonth_CanStillBeRead()
    {
        var u = await UserWithLastMonthsPlanAsync();

        var json = await api.GetJsonAsync(u.Id, $"/plans/{LastMonth}");

        Assert.True(json.GetProperty("closed").GetBoolean());
        Assert.Equal(10000m, json.GetProperty("plannedSpending").GetDecimal());
    }

    // --- Check 3: the current month works --------------------------------------------------------------------

    [Fact]
    public async Task CurrentMonth_CanBeChanged()
    {
        var u = await UserWithLastMonthsPlanAsync();

        var response = await api.SendAsync(HttpMethod.Put, u.Id, $"/plans/{TestData.ThisMonth}/limits/{u.Food}", """{ "amount": 5000 }""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await response.JsonAsync()).GetProperty("closed").GetBoolean());
    }

    private record TestUser(int Id, int Food, int Salary);

    /// <summary>A plan for last month, saved in the database (the API refuses it now): Food 10 000, Salary 50 000, target 5 000.</summary>
    private async Task<TestUser> UserWithLastMonthsPlanAsync()
    {
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        var u = new TestUser(userId, await api.CreateCategoryAsync(userId, "Food"), await api.CreateCategoryAsync(userId, "Salary", "income"));
        Months.TryParse(LastMonth, out var month);
        await api.QueryDbAsync(async db =>
        {
            db.Plans.Add(new Plan
            {
                UserId = userId, Month = month, SavingsTarget = 5000,
                Items = [new PlanItem { CategoryId = u.Food, Amount = 10000 }, new PlanItem { CategoryId = u.Salary, Amount = 50000 }],
            });
            return await db.SaveChangesAsync();
        });
        return u;
    }

    private Task<string> SnapshotAsync(int userId) => api.QueryDbAsync(async db =>
    {
        var plan = await db.Plans.AsNoTracking().Include(p => p.Items).SingleAsync(p => p.UserId == userId);
        return $"{plan.SavingsTarget} {plan.UpdatedAt:O} " + string.Join(",", plan.Items.OrderBy(i => i.Id).Select(i => $"{i.CategoryId}={i.Amount}"));
    });

    private static async Task AssertRefusedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("closed", (await response.JsonAsync()).GetProperty("title").GetString());
    }
}
