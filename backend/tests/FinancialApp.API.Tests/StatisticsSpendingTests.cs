using System.Net;

namespace FinancialApp.API.Tests;

/// <summary>GET /statistics/spending?month= (T3FIN-176), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class StatisticsSpendingTests(ApiFactory api)
{
    // --- Check 1: the current month ----------------------------------------------------------------

    [Fact]
    public async Task CurrentMonth_ListsCategoriesSubcategoriesAndTheTotal()
    {
        var userId = await UserWithSpendingAsync();

        var json = await api.GetJsonAsync(userId, $"/statistics/spending?month={TestData.ThisMonth}");

        Assert.Equal(TestData.ThisMonth, json.GetProperty("month").GetString());
        Assert.Equal("RUB", json.GetProperty("currency").GetString());
        Assert.Equal(18000m, json.GetProperty("total").GetDecimal());
        var categories = json.GetProperty("categories");
        Assert.Equal("Living", categories[0].GetProperty("name").GetString());
        Assert.Equal(15000m, categories[0].GetProperty("total").GetDecimal());
        var rent = categories[0].GetProperty("subcategories")[0];
        Assert.Equal(("Rent", 15000m), (rent.GetProperty("name").GetString(), rent.GetProperty("total").GetDecimal()));
        Assert.Equal("Food", categories[1].GetProperty("name").GetString());
        Assert.Equal(3000m, categories[1].GetProperty("total").GetDecimal());
        Assert.Empty(categories[1].GetProperty("subcategories").EnumerateArray());
    }

    [Fact]
    public async Task NoMonth_IsTheCurrentMonth()
    {
        var userId = await UserWithSpendingAsync();

        var json = await api.GetJsonAsync(userId, "/statistics/spending");

        Assert.Equal(TestData.ThisMonth, json.GetProperty("month").GetString());
        Assert.Equal(18000m, json.GetProperty("total").GetDecimal());
    }

    // --- Check 2: a month with no data ------------------------------------------------------------------

    [Fact]
    public async Task MonthWithNoData_EmptyListAndTotal0()
    {
        var userId = await UserWithSpendingAsync();

        var response = await api.SendAsync(HttpMethod.Get, userId, "/statistics/spending?month=2025-01");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.JsonAsync();
        Assert.Empty(json.GetProperty("categories").EnumerateArray());
        Assert.Equal(0m, json.GetProperty("total").GetDecimal());
    }

    // --- Check 3: month=abc ---------------------------------------------------------------------------------

    [Theory]
    [InlineData("abc")]
    [InlineData("2026-13")]
    [InlineData("2026-1-01")]
    public async Task WrongMonth_IsAnErrorNamingTheField(string month)
    {
        var userId = await UserWithSpendingAsync();

        var response = await api.SendAsync(HttpMethod.Get, userId, $"/statistics/spending?month={month}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty("month", out _));
    }

    // --- Check 4: another user -----------------------------------------------------------------------------

    [Fact]
    public async Task AnotherUser_SeesNoneOfTheFirstUsersData()
    {
        await UserWithSpendingAsync();
        var other = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(other, "RUB");

        var json = await api.GetJsonAsync(other, "/statistics/spending");

        Assert.Empty(json.GetProperty("categories").EnumerateArray());
        Assert.Equal(0m, json.GetProperty("total").GetDecimal());
    }

    // --- Check 5: no login -------------------------------------------------------------------------------------

    [Fact]
    public async Task WithoutLogin_IsNotAuthorized() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.SendAsync(HttpMethod.Get, null, "/statistics/spending")).StatusCode);

    [Fact]
    public async Task NoPrimaryCurrency_IsRefused()
    {
        var userId = await api.CreateUserAsync();

        Assert.Equal(HttpStatusCode.Conflict, (await api.SendAsync(HttpMethod.Get, userId, "/statistics/spending")).StatusCode);
    }

    private async Task<int> UserWithSpendingAsync()
    {
        await api.UseSimpleRatesAsync();
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        var wallet = await api.CreateWalletAsync(userId, "Card", "RUB", 100000);
        var food = await api.CreateCategoryAsync(userId, "Food");
        var living = await api.CreateCategoryAsync(userId, "Living");
        var rent = await api.CreateSubcategoryAsync(userId, living, "Rent");
        await api.AddExpenseAsync(userId, wallet, 3000, food);
        await api.AddExpenseAsync(userId, wallet, 15000, living, rent);
        await api.AddIncomeAsync(userId, wallet, 5000);
        return userId;
    }
}
