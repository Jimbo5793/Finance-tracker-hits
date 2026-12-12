using System.Net;
using FinancialApp.BLL.Models;
using FinancialApp.BLL.Services;
using FinancialApp.DB.Entities;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace FinancialApp.API.Tests;

/// <summary>The rule: a month before the current month is closed (T3FIN-221), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class MonthRuleTests(ApiFactory api)
{
    // --- Check 1: closed from the first day of the next month, in one time zone ------------------------------

    [Fact]
    public void Rule_UsesTheConfiguredTimeZone_ForTheWholeApp()
    {
        // 30 November 18:00 UTC is already 1 December 01:00 in Tomsk (UTC+7).
        var now = DateTimeOffset.Parse("2026-11-30T18:00:00Z");

        Assert.False(Rule(now, "UTC").IsClosed(new DateOnly(2026, 11, 15)));
        Assert.True(Rule(now, "Asia/Tomsk").IsClosed(new DateOnly(2026, 11, 15)));
        Assert.Equal(new DateOnly(2026, 12, 1), Rule(now, "Asia/Tomsk").Today);
    }

    [Fact]
    public void DefaultTimeZone_IsUtc() => Assert.Equal("UTC", new AppTimeOptions().TimeZone);

    // --- Check 2: last day, first day, yesterday on the first day -----------------------------------------------

    [Fact]
    public void LastDayOfAMonth_ThatMonthIsOpen_ThePreviousOneClosed()
    {
        var rule = Rule(DateTimeOffset.Parse("2026-11-30T23:59:59Z"));

        Assert.False(rule.IsClosed(new DateOnly(2026, 11, 30)));
        Assert.False(rule.IsClosed(new DateOnly(2026, 11, 1)));
        Assert.True(rule.IsClosed(new DateOnly(2026, 10, 31)));
        Assert.Equal(new DateOnly(2026, 11, 1), rule.CurrentMonth);
    }

    [Fact]
    public void FirstDayOfTheNextMonth_TheMonthOfYesterdayIsClosed()
    {
        var rule = Rule(DateTimeOffset.Parse("2026-12-01T00:00:00Z"));
        var yesterday = rule.Today.AddDays(-1);

        Assert.Equal(new DateOnly(2026, 11, 30), yesterday);
        Assert.True(rule.IsClosed(yesterday));
        Assert.False(rule.IsClosed(rule.Today));
        Assert.True(rule.IsCurrent(rule.Today));
    }

    [Fact]
    public void FutureMonths_AreNotClosed()
    {
        var rule = Rule(DateTimeOffset.Parse("2026-12-13T12:00:00Z"));

        Assert.False(rule.IsClosed(new DateOnly(2027, 1, 1)));
        Assert.False(rule.IsCurrent(new DateOnly(2027, 1, 1)));
    }

    [Fact]
    public void NewYear_DecemberIsClosedOnTheFirstOfJanuary()
    {
        var rule = Rule(DateTimeOffset.Parse("2027-01-01T00:00:01Z"));

        Assert.True(rule.IsClosed(new DateOnly(2026, 12, 31)));
    }

    // --- Check 3: the operations and the plans use this rule ------------------------------------------------------

    [Fact]
    public async Task OnTheFirstDay_TheApiTreatsYesterdayAsAClosedMonth()
    {
        var firstOfNextMonth = Months.FirstDay(TestData.Today).AddMonths(1);
        var yesterday = firstOfNextMonth.AddDays(-1);
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        var wallet = await api.CreateWalletAsync(userId, "Card", "RUB", 1000);
        var expense = await api.InsertOperationAsync(wallet, OperationTypes.Expense, 10, yesterday);

        var (app, _) = api.WithClock(new DateTimeOffset(firstOfNextMonth.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
        await using var _ = app;

        Assert.Equal(HttpStatusCode.Conflict, (await app.SendAsync(HttpMethod.Delete, userId, $"/operations/{expense}")).StatusCode);
        var plan = await (await app.SendAsync(HttpMethod.Get, userId, $"/plans/{Months.ToText(yesterday)}")).JsonAsync();
        Assert.True(plan.GetProperty("closed").GetBoolean());
        var current = await (await app.SendAsync(HttpMethod.Get, userId, $"/plans/{Months.ToText(firstOfNextMonth)}")).JsonAsync();
        Assert.False(current.GetProperty("closed").GetBoolean());
    }

    private static MonthRule Rule(DateTimeOffset now, string zone = "UTC") =>
        new(new FakeTimeProvider(now), Options.Create(new AppTimeOptions { TimeZone = zone }));
}
