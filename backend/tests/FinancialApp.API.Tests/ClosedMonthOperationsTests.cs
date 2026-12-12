using System.Net;
using FinancialApp.BLL.Services;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.API.Tests;

/// <summary>Refusing delete and moving an operation's date into or out of a closed month (T3FIN-223), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class ClosedMonthOperationsTests(ApiFactory api)
{
    private static DateOnly LastMonth => Months.FirstDay(TestData.Today).AddMonths(-1);

    // --- Check 1: delete in a closed month ----------------------------------------------------------------

    [Fact]
    public async Task DeleteExpenseOfAClosedMonth_IsRefused_AndItStays()
    {
        var (userId, wallet) = await UserAsync();
        var expense = await api.InsertOperationAsync(wallet, OperationTypes.Expense, 100, LastMonth.AddDays(5));

        var response = await api.SendAsync(HttpMethod.Delete, userId, $"/operations/{expense}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(OperationService.PreviousMonthMessage, (await response.JsonAsync()).GetProperty("title").GetString());
        Assert.True(await api.QueryDbAsync(db => db.Operations.AnyAsync(o => o.Id == expense)));
    }

    // --- Check 2: moving into a closed month ---------------------------------------------------------------------

    [Fact]
    public async Task MoveExpenseOfThisMonthIntoAClosedMonth_IsRefused_AndTheDateStays()
    {
        var (userId, wallet) = await UserAsync();
        var expense = await api.AddExpenseAsync(userId, wallet, 100);

        var response = await api.SendAsync(HttpMethod.Put, userId, $"/operations/{expense}",
            $$"""{ "walletId": {{wallet}}, "title": "Lunch", "amount": 100, "date": "{{LastMonth.AddDays(27):yyyy-MM-dd}}" }""");

        // A refusal with the reason, on the date field (PUT has named "date" for a previous month since T3FIN-152).
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(OperationService.MoveIntoClosedMonthMessage,
            (await response.JsonAsync()).GetProperty("errors").GetProperty("date")[0].GetString());
        Assert.Equal(TestData.Today, await DateAsync(expense));
    }

    [Fact]
    public async Task MoveExpenseOfAClosedMonthIntoThisMonth_IsRefused()
    {
        var (userId, wallet) = await UserAsync();
        var expense = await api.InsertOperationAsync(wallet, OperationTypes.Expense, 100, LastMonth.AddDays(5));

        var response = await api.SendAsync(HttpMethod.Put, userId, $"/operations/{expense}",
            $$"""{ "walletId": {{wallet}}, "title": "Lunch", "amount": 100, "date": "{{TestData.Today:yyyy-MM-dd}}" }""");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(LastMonth.AddDays(5), await DateAsync(expense));
    }

    [Fact]
    public async Task MoveWithinThisMonth_StillWorks()
    {
        var (userId, wallet) = await UserAsync();
        var expense = await api.AddExpenseAsync(userId, wallet, 100);
        var firstDay = Months.FirstDay(TestData.Today);

        var response = await api.SendAsync(HttpMethod.Put, userId, $"/operations/{expense}",
            $$"""{ "walletId": {{wallet}}, "title": "Lunch", "amount": 100, "date": "{{firstDay:yyyy-MM-dd}}" }""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(firstDay, await DateAsync(expense));
    }

    // --- Check 3: on the first day, yesterday's operation ------------------------------------------------------------

    [Fact]
    public async Task OnTheFirstDayOfANewMonth_EditingAnOperationOfYesterday_IsRefused()
    {
        var (userId, wallet) = await UserAsync();
        var firstOfNextMonth = Months.FirstDay(TestData.Today).AddMonths(1);
        var yesterday = firstOfNextMonth.AddDays(-1);
        var expense = await api.InsertOperationAsync(wallet, OperationTypes.Expense, 100, yesterday);
        var (app, _) = api.WithClock(new DateTimeOffset(firstOfNextMonth.ToDateTime(new TimeOnly(0, 5)), TimeSpan.Zero));
        await using var _ = app;

        var response = await app.SendAsync(HttpMethod.Put, userId, $"/operations/{expense}",
            $$"""{ "walletId": {{wallet}}, "title": "Lunch", "amount": 200 }""");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(100m, await api.QueryDbAsync(db => db.Operations.Where(o => o.Id == expense).Select(o => o.Amount).SingleAsync()));
    }

    [Fact]
    public async Task OnTheLastDayOfTheMonth_EditingItsOperation_Works()
    {
        var (userId, wallet) = await UserAsync();
        var lastDay = Months.FirstDay(TestData.Today).AddMonths(1).AddDays(-1);
        var expense = await api.InsertOperationAsync(wallet, OperationTypes.Expense, 100, lastDay);
        var (app, _) = api.WithClock(new DateTimeOffset(lastDay.ToDateTime(new TimeOnly(23, 59)), TimeSpan.Zero));
        await using var _ = app;

        var response = await app.SendAsync(HttpMethod.Put, userId, $"/operations/{expense}",
            $$"""{ "walletId": {{wallet}}, "title": "Lunch", "amount": 200 }""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<(int UserId, int Wallet)> UserAsync()
    {
        var userId = await api.CreateUserAsync();
        return (userId, await api.CreateWalletAsync(userId, "Card", "RUB", 10000));
    }

    private Task<DateOnly> DateAsync(int operationId) => api.QueryDbAsync(async db =>
        DateOnly.FromDateTime(await db.Operations.Where(o => o.Id == operationId).Select(o => o.OccurredAt).SingleAsync()));
}
