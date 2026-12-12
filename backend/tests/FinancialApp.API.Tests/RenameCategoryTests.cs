using System.Net;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.API.Tests;

/// <summary>PUT /categories/{id}: rename a category (T3FIN-231), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class RenameCategoryTests(ApiFactory api)
{
    // --- Check 1: Food with 3 expenses becomes Groceries ---------------------------------------------------

    [Fact]
    public async Task RenameFoodWith3Expenses_TheExpensesShowGroceries_WithTheSameAmounts()
    {
        await api.UseSimpleRatesAsync();
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        var wallet = await api.CreateWalletAsync(userId, "Card", "RUB", 10000);
        var food = await api.CreateCategoryAsync(userId, "Food");
        var ids = new[] { await api.AddExpenseAsync(userId, wallet, 100, food), await api.AddExpenseAsync(userId, wallet, 200, food), await api.AddExpenseAsync(userId, wallet, 300, food) };

        var response = await Put(userId, food, """{ "name": "Groceries" }""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Groceries", (await response.JsonAsync()).GetProperty("name").GetString());
        var spending = await api.GetJsonAsync(userId, "/statistics/spending");
        var category = Assert.Single(spending.GetProperty("categories").EnumerateArray());
        Assert.Equal(("Groceries", 600m), (category.GetProperty("name").GetString(), category.GetProperty("total").GetDecimal()));
        var operations = await api.QueryDbAsync(db => db.Operations.Where(o => ids.Contains(o.Id)).OrderBy(o => o.Id).ToListAsync());
        Assert.All(operations, o => Assert.Equal(food, o.CategoryId));
        Assert.Equal([100m, 200m, 300m], operations.Select(o => o.Amount));
        Assert.Contains("Groceries", (await api.GetJsonAsync(userId, "/categories")).EnumerateArray().Select(c => c.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task Rename_IsWrittenToTheAuditLog()
    {
        var userId = await api.CreateUserAsync();
        var food = await api.CreateCategoryAsync(userId, "Food");

        await Put(userId, food, """{ "name": "Groceries" }""");

        var data = await api.QueryDbAsync(db => db.AuditLog
            .Where(a => a.EntityId == food && a.Action == AuditActions.CategoryUpdated).Select(a => a.Data).SingleAsync());
        Assert.Contains("Food", data);
        Assert.Contains("Groceries", data);
    }

    [Fact]
    public async Task SameNameInAnotherCase_IsFine()
    {
        var userId = await api.CreateUserAsync();
        var food = await api.CreateCategoryAsync(userId, "Food");

        Assert.Equal(HttpStatusCode.OK, (await Put(userId, food, """{ "name": "FOOD" }""")).StatusCode);
    }

    // --- Check 2: the name of another category ----------------------------------------------------------------

    [Theory]
    [InlineData("Transport")]
    [InlineData("transport")]
    public async Task NameOfAnotherCategory_IsAnErrorNamingTheField(string name)
    {
        var userId = await api.CreateUserAsync();
        var food = await api.CreateCategoryAsync(userId, "Food");
        await api.CreateCategoryAsync(userId, "Transport");

        await AssertFieldErrorAsync(await Put(userId, food, $$"""{ "name": "{{name}}" }"""));
        Assert.Equal("Food", await NameAsync(food));
    }

    // --- Check 3: an empty name -----------------------------------------------------------------------------------

    [Theory]
    [InlineData("""{ "name": "" }""")]
    [InlineData("""{ "name": "   " }""")]
    [InlineData("""{ }""")]
    public async Task EmptyName_IsAnErrorNamingTheField(string body)
    {
        var userId = await api.CreateUserAsync();
        var food = await api.CreateCategoryAsync(userId, "Food");

        await AssertFieldErrorAsync(await Put(userId, food, body));
        Assert.Equal("Food", await NameAsync(food));
    }

    // --- Check 4: another user's category -------------------------------------------------------------------------

    [Fact]
    public async Task CategoryOfAnotherUser_IsNotFound()
    {
        var owner = await api.CreateUserAsync();
        var food = await api.CreateCategoryAsync(owner, "Food");

        var response = await Put(await api.CreateUserAsync(), food, """{ "name": "Mine" }""");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Category not found.", (await response.JsonAsync()).GetProperty("title").GetString());
        Assert.Equal("Food", await NameAsync(food));
    }

    // --- Check 5: no login ------------------------------------------------------------------------------------------

    [Fact]
    public async Task WithoutLogin_IsNotAuthorized() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.SendAsync(HttpMethod.Put, null, "/categories/12000001", """{ "name": "x" }""")).StatusCode);

    private Task<HttpResponseMessage> Put(int userId, int categoryId, string body) =>
        api.SendAsync(HttpMethod.Put, userId, $"/categories/{categoryId}", body);

    private Task<string> NameAsync(int categoryId) =>
        api.QueryDbAsync(db => db.Categories.Where(c => c.Id == categoryId).Select(c => c.Name).SingleAsync());

    private static async Task AssertFieldErrorAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty("name", out _));
    }
}
