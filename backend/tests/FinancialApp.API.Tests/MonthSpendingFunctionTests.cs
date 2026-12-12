using FinancialApp.BLL.Models;
using FinancialApp.BLL.Services;
using FinancialApp.DB.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace FinancialApp.API.Tests;

/// <summary>The function behind the spending statistics (T3FIN-175), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class MonthSpendingFunctionTests(ApiFactory api)
{
    // --- Check 1: Food 3 000 + Transport 1 000 --------------------------------------------------------

    [Fact]
    public async Task FoodAndTransport_TotalIs4000()
    {
        var (userId, wallet) = await UserAsync();
        var food = await api.CreateCategoryAsync(userId, "Food");
        var transport = await api.CreateCategoryAsync(userId, "Transport");
        await api.AddExpenseAsync(userId, wallet, 2000, food);
        await api.AddExpenseAsync(userId, wallet, 1000, food);
        await api.AddExpenseAsync(userId, wallet, 1000, transport);

        var result = await SpendingAsync(userId);

        Assert.Equal(4000m, result.Total);
        Assert.Equal("RUB", result.Currency);
        Assert.Equal(TestData.ThisMonth, result.Month);
        Assert.Equal([("Food", 3000m), ("Transport", 1000m)], result.Categories.Select(c => (c.Name, c.Total)));
    }

    // --- Check 2: Rent under Living ---------------------------------------------------------------------

    [Fact]
    public async Task RentUnderLiving_LivingShows15000()
    {
        var (userId, wallet) = await UserAsync();
        var living = await api.CreateCategoryAsync(userId, "Living");
        var rent = await api.CreateSubcategoryAsync(userId, living, "Rent");
        await api.AddExpenseAsync(userId, wallet, 15000, living, rent);

        var result = await SpendingAsync(userId);

        var category = Assert.Single(result.Categories);
        Assert.Equal(("Living", 15000m), (category.Name, category.Total));
        var sub = Assert.Single(category.Subcategories);
        Assert.Equal((rent, "Rent", 15000m), (sub.SubcategoryId, sub.Name, sub.Total));
        Assert.Equal(15000m, result.Total);
    }

    [Fact]
    public async Task ExpensesWithoutSubcategory_CountForTheCategoryOnly()
    {
        var (userId, wallet) = await UserAsync();
        var living = await api.CreateCategoryAsync(userId, "Living");
        var rent = await api.CreateSubcategoryAsync(userId, living, "Rent");
        await api.AddExpenseAsync(userId, wallet, 15000, living, rent);
        await api.AddExpenseAsync(userId, wallet, 500, living);
        await api.AddExpenseAsync(userId, wallet, 70);

        var result = await SpendingAsync(userId);

        Assert.Equal(15500m, result.Categories[0].Total);
        Assert.Equal(15000m, Assert.Single(result.Categories[0].Subcategories).Total);
        var none = result.Categories[1];
        Assert.Equal((null, StatisticsService.NoCategoryName, 70m), (none.CategoryId, none.Name, none.Total));
        Assert.Equal(15570m, result.Total);
    }

    // --- Check 3: transfers and incomes do not count -------------------------------------------------------

    [Fact]
    public async Task TransferAndIncome_DoNotChangeTheTotals()
    {
        var (userId, wallet) = await UserAsync();
        var food = await api.CreateCategoryAsync(userId, "Food");
        await api.AddExpenseAsync(userId, wallet, 3000, food);
        var cash = await api.CreateWalletAsync(userId, "Cash", "RUB", 0);

        await api.AddTransferAsync(userId, wallet, cash, 1000);
        await api.AddIncomeAsync(userId, wallet, 5000, await api.CreateCategoryAsync(userId, "Salary", "income"));

        var result = await SpendingAsync(userId);
        Assert.Equal(3000m, result.Total);
        Assert.Equal("Food", Assert.Single(result.Categories).Name);
    }

    // --- Check 4: 50 EUR at 100 is 5 000 RUB -------------------------------------------------------------------

    [Fact]
    public async Task FiftyEur_CountsAs5000Rub()
    {
        var (userId, _) = await UserAsync();
        var eur = await api.CreateWalletAsync(userId, "Euro", "EUR", 100);
        var food = await api.CreateCategoryAsync(userId, "Food");
        await api.AddExpenseAsync(userId, eur, 50, food);

        var result = await SpendingAsync(userId);

        Assert.Equal(5000m, result.Total);
        Assert.Equal(5000m, result.Categories[0].Total);
    }

    [Fact]
    public async Task EachExpense_UsesTheRateOfItsOwnDate()
    {
        var (userId, _) = await UserAsync();
        var eur = await api.CreateWalletAsync(userId, "Euro", "EUR", 100);
        var lastMonth = Months.FirstDay(TestData.Today).AddMonths(-1);
        await api.SaveRatesAsync(lastMonth, new Dictionary<string, decimal> { ["USD"] = 1m, ["EUR"] = 1m, ["RUB"] = 90m });
        await api.InsertOperationAsync(eur, OperationTypes.Expense, 10, lastMonth.AddDays(3));

        var result = await SpendingAsync(userId, lastMonth);

        Assert.Equal(900m, result.Total); // the rate of that day, not today's 100
    }

    [Fact]
    public async Task CurrencyWithoutRate_IsRefused_InsteadOfATotalWithoutIt()
    {
        var (userId, _) = await UserAsync();
        var idr = await api.CreateWalletAsync(userId, "Bali", "IDR", 100000);
        await api.AddExpenseAsync(userId, idr, 5000);

        var result = await Service(s => s.GetSpendingAsync(userId, TestData.Today));

        Assert.Equal(ResultStatus.Refused, result.Status);
        Assert.Contains("IDR", result.Message);
    }

    // --- Check 5: a month without expenses ------------------------------------------------------------------------

    [Fact]
    public async Task MonthWithoutExpenses_EmptyListAndTotal0()
    {
        var (userId, wallet) = await UserAsync();
        await api.AddExpenseAsync(userId, wallet, 100);

        var result = await SpendingAsync(userId, Months.FirstDay(TestData.Today).AddMonths(-2));

        Assert.Empty(result.Categories);
        Assert.Equal(0m, result.Total);
    }

    private async Task<(int UserId, int WalletId)> UserAsync()
    {
        await api.UseSimpleRatesAsync(rubPerEur: 100m);
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        return (userId, await api.CreateWalletAsync(userId, "Card", "RUB", 100000));
    }

    private async Task<MonthSpendingDto> SpendingAsync(int userId, DateOnly? month = null)
    {
        var result = await Service(s => s.GetSpendingAsync(userId, month ?? TestData.Today));
        Assert.Equal(ResultStatus.Ok, result.Status);
        return result.Value!;
    }

    private async Task<T> Service<T>(Func<IStatisticsService, Task<T>> call)
    {
        using var scope = api.Services.CreateScope();
        return await call(scope.ServiceProvider.GetRequiredService<IStatisticsService>());
    }
}
