using System.Net;
using System.Text.Json;
using FinancialApp.BLL.Services;
using FinancialApp.DB.Entities;

namespace FinancialApp.API.Tests;

/// <summary>GET /statistics/summary?month=: income, expenses and the result of a month (T3FIN-212), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class MonthlySummaryTests(ApiFactory api)
{
    // --- Check 1: 50 000 in, 42 000 out --------------------------------------------------------------------

    [Fact]
    public async Task Income50000_Expenses42000_Result8000()
    {
        var (userId, card) = await UserAsync();
        await api.AddIncomeAsync(userId, card, 50000);
        await api.AddExpenseAsync(userId, card, 40000);
        await api.AddExpenseAsync(userId, card, 2000);

        var json = await api.GetJsonAsync(userId, $"/statistics/summary?month={TestData.ThisMonth}");

        Assert.Equal((50000m, 42000m, 8000m), Figures(json));
        Assert.Equal("RUB", json.GetProperty("currency").GetString());
        Assert.Equal(TestData.ThisMonth, json.GetProperty("month").GetString());
    }

    // --- Check 2: a negative result ---------------------------------------------------------------------------

    [Fact]
    public async Task Income30000_Expenses35000_ResultMinus5000()
    {
        var (userId, card) = await UserAsync();
        await api.AddIncomeAsync(userId, card, 30000);
        await api.AddExpenseAsync(userId, card, 35000);

        Assert.Equal((30000m, 35000m, -5000m), Figures(await api.GetJsonAsync(userId, "/statistics/summary")));
    }

    // --- Check 3: a transfer is in neither ---------------------------------------------------------------------

    [Fact]
    public async Task TransferFromCardToCash_IsInNeitherIncomeNorExpenses()
    {
        var (userId, card) = await UserAsync();
        await api.AddIncomeAsync(userId, card, 50000);
        await api.AddExpenseAsync(userId, card, 42000);
        var cash = await api.CreateWalletAsync(userId, "Cash");

        await api.AddTransferAsync(userId, card, cash, 1000);

        Assert.Equal((50000m, 42000m, 8000m), Figures(await api.GetJsonAsync(userId, "/statistics/summary")));
    }

    [Fact]
    public async Task OperationsInEur_AreConverted()
    {
        var (userId, _) = await UserAsync();
        var eur = await api.CreateWalletAsync(userId, "Euro", "EUR", 1000);
        await api.AddIncomeAsync(userId, eur, 500);
        await api.AddExpenseAsync(userId, eur, 20);

        Assert.Equal((50000m, 2000m, 48000m), Figures(await api.GetJsonAsync(userId, "/statistics/summary")));
    }

    // --- Check 4: a month without operations -----------------------------------------------------------------------

    [Fact]
    public async Task MonthWithoutOperations_All0_NotAnError()
    {
        var (userId, card) = await UserAsync();
        await api.InsertOperationAsync(card, OperationTypes.Expense, 100, Months.FirstDay(TestData.Today).AddMonths(-1));

        var response = await api.SendAsync(HttpMethod.Get, userId, "/statistics/summary?month=2025-06");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((0m, 0m, 0m), Figures(await response.JsonAsync()));
    }

    [Fact]
    public async Task WrongMonth_IsAnErrorNamingTheField()
    {
        var (userId, _) = await UserAsync();

        var response = await api.SendAsync(HttpMethod.Get, userId, "/statistics/summary?month=abc");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty("month", out _));
    }

    // --- Check 5: no login ------------------------------------------------------------------------------------------

    [Fact]
    public async Task WithoutLogin_IsNotAuthorized() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.SendAsync(HttpMethod.Get, null, "/statistics/summary")).StatusCode);

    private async Task<(int UserId, int Card)> UserAsync()
    {
        await api.UseSimpleRatesAsync();
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        return (userId, await api.CreateWalletAsync(userId, "Card", "RUB", 100000));
    }

    private static (decimal Income, decimal Expenses, decimal Result) Figures(JsonElement json) =>
        (json.GetProperty("income").GetDecimal(), json.GetProperty("expenses").GetDecimal(), json.GetProperty("result").GetDecimal());
}
