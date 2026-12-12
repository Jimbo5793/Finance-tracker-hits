using System.Net;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.API.Tests;

/// <summary>DELETE /categories/{id}: delete an unused category (T3FIN-232), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class DeleteCategoryTests(ApiFactory api)
{
    // --- Check 1: Gifts without operations ----------------------------------------------------------------

    [Fact]
    public async Task GiftsWithoutOperations_IsGoneFromTheListAndFromThePlanOfTheCurrentMonth()
    {
        var userId = await api.CreateUserAsync();
        await api.SetPrimaryCurrencyAsync(userId, "RUB");
        var gifts = await api.CreateCategoryAsync(userId, "Gifts");
        await api.CreateCategoryAsync(userId, "Food");
        (await api.SendAsync(HttpMethod.Put, userId, $"/plans/{TestData.ThisMonth}/limits/{gifts}", """{ "amount": 2000 }""")).EnsureSuccessStatusCode();

        var response = await Delete(userId, gifts);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(["Food"], (await api.GetJsonAsync(userId, "/categories")).EnumerateArray().Select(c => c.GetProperty("name").GetString()));
        var plan = await api.GetJsonAsync(userId, $"/plans/{TestData.ThisMonth}");
        Assert.DoesNotContain(plan.GetProperty("expenses").EnumerateArray(), e => e.GetProperty("categoryId").GetInt32() == gifts);
        Assert.Equal(0m, plan.GetProperty("plannedSpending").GetDecimal());
        Assert.False(await api.QueryDbAsync(db => db.PlanItems.AnyAsync(i => i.CategoryId == gifts)));
        Assert.True(await api.QueryDbAsync(db => db.AuditLog.AnyAsync(a => a.EntityId == gifts && a.Action == AuditActions.CategoryDeleted)));
    }

    // --- Check 2: Food with 3 expenses ----------------------------------------------------------------------

    [Fact]
    public async Task FoodWith3Expenses_IsRefusedWithTheCount_AndStays()
    {
        var userId = await api.CreateUserAsync();
        var wallet = await api.CreateWalletAsync(userId, "Card", "RUB", 1000);
        var food = await api.CreateCategoryAsync(userId, "Food");
        for (var i = 1; i <= 3; i++) await api.AddExpenseAsync(userId, wallet, i * 10, food);

        var response = await Delete(userId, food);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("3 operations", (await response.JsonAsync()).GetProperty("title").GetString());
        Assert.True(await ExistsAsync(food));
    }

    // --- Check 3: a category with subcategories -----------------------------------------------------------------

    [Fact]
    public async Task CategoryWithSubcategories_IsRefused()
    {
        var userId = await api.CreateUserAsync();
        var living = await api.CreateCategoryAsync(userId, "Living");
        await api.CreateSubcategoryAsync(userId, living, "Rent");

        var response = await Delete(userId, living);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("1 subcategory", (await response.JsonAsync()).GetProperty("title").GetString());
        Assert.True(await ExistsAsync(living));
    }

    // --- Check 4: another user's category -------------------------------------------------------------------------

    [Fact]
    public async Task CategoryOfAnotherUser_IsNotFound()
    {
        var owner = await api.CreateUserAsync();
        var gifts = await api.CreateCategoryAsync(owner, "Gifts");

        var response = await Delete(await api.CreateUserAsync(), gifts);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Category not found.", (await response.JsonAsync()).GetProperty("title").GetString());
        Assert.True(await ExistsAsync(gifts));
    }

    [Fact]
    public async Task WithoutLogin_IsNotAuthorized() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.SendAsync(HttpMethod.Delete, null, "/categories/12000001")).StatusCode);

    private Task<HttpResponseMessage> Delete(int userId, int categoryId) =>
        api.SendAsync(HttpMethod.Delete, userId, $"/categories/{categoryId}");

    private Task<bool> ExistsAsync(int categoryId) => api.QueryDbAsync(db => db.Categories.AnyAsync(c => c.Id == categoryId));
}
