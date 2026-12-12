using System.Net;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.API.Tests;

/// <summary>The order of categories and PUT /categories/order (T3FIN-233). The migration itself is in <see cref="MigrationTests"/>.</summary>
[Collection(ApiCollection.Name)]
public class CategoryOrderTests(ApiFactory api)
{
    // --- Check 2: Home, Food, Transport ----------------------------------------------------------------------

    [Fact]
    public async Task SendHomeFoodTransport_GetReturnsThisOrder_AlsoInANewSession()
    {
        var userId = await api.CreateUserAsync();
        var food = await api.CreateCategoryAsync(userId, "Food");
        var transport = await api.CreateCategoryAsync(userId, "Transport");
        var home = await api.CreateCategoryAsync(userId, "Home");

        var response = await Put(userId, $$"""{ "categoryIds": [{{home}}, {{food}}, {{transport}}] }""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["Home", "Food", "Transport"], Names(await response.JsonAsync()));
        // A new login is just a new request for the same user: the order is saved, not kept in the session.
        Assert.Equal(["Home", "Food", "Transport"], Names(await api.GetJsonAsync(userId, "/categories")));
        Assert.Equal(["Home", "Food", "Transport"], Names(await api.GetJsonAsync(userId, "/categories?kind=expense")));
    }

    [Fact]
    public async Task ReorderingOneKind_LeavesTheOtherKindInItsPlaces()
    {
        var userId = await api.CreateUserAsync();
        var food = await api.CreateCategoryAsync(userId, "Food");
        await api.CreateCategoryAsync(userId, "Salary", "income");
        var transport = await api.CreateCategoryAsync(userId, "Transport");

        await Put(userId, $$"""{ "categoryIds": [{{transport}}, {{food}}] }""");

        Assert.Equal(["Transport", "Salary", "Food"], Names(await api.GetJsonAsync(userId, "/categories")));
    }

    [Fact]
    public async Task Reorder_IsWrittenToTheAuditLog()
    {
        var userId = await api.CreateUserAsync();
        var a = await api.CreateCategoryAsync(userId, "A");
        var b = await api.CreateCategoryAsync(userId, "B");

        await Put(userId, $$"""{ "categoryIds": [{{b}}, {{a}}] }""");

        Assert.True(await api.QueryDbAsync(db => db.AuditLog.AnyAsync(x => x.UserId == userId && x.Action == AuditActions.CategoriesReordered)));
    }

    [Theory]
    [InlineData("""{ "categoryIds": [] }""")]
    [InlineData("""{ }""")]
    [InlineData("""{ "categoryIds": ["x"] }""")]
    [InlineData("""{ "categoryIds": [1] }""")]
    public async Task WrongList_IsAnErrorNamingTheField_AndNothingChanges(string body)
    {
        var userId = await api.CreateUserAsync();
        await api.CreateCategoryAsync(userId, "Food");
        await api.CreateCategoryAsync(userId, "Transport");

        var response = await Put(userId, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty("categoryIds", out _));
        Assert.Equal(["Food", "Transport"], Names(await api.GetJsonAsync(userId, "/categories")));
    }

    [Fact]
    public async Task SameIdTwice_OrAnotherUsersCategory_IsAnError()
    {
        var userId = await api.CreateUserAsync();
        var food = await api.CreateCategoryAsync(userId, "Food");
        var others = await api.CreateCategoryAsync(await api.CreateUserAsync(), "Theirs");

        Assert.Equal(HttpStatusCode.BadRequest, (await Put(userId, $$"""{ "categoryIds": [{{food}}, {{food}}] }""")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Put(userId, $$"""{ "categoryIds": [{{food}}, {{others}}] }""")).StatusCode);
    }

    // --- Check 3: a new category goes to the end ---------------------------------------------------------------

    [Fact]
    public async Task NewCategory_IsAddedAtTheEnd()
    {
        var userId = await api.CreateUserAsync();
        var food = await api.CreateCategoryAsync(userId, "Food");
        var home = await api.CreateCategoryAsync(userId, "Home");
        await Put(userId, $$"""{ "categoryIds": [{{home}}, {{food}}] }""");

        await api.CreateCategoryAsync(userId, "Apples");

        Assert.Equal(["Home", "Food", "Apples"], Names(await api.GetJsonAsync(userId, "/categories")));
    }

    [Fact]
    public async Task WithoutLogin_IsNotAuthorized() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.SendAsync(HttpMethod.Put, null, "/categories/order", """{ "categoryIds": [1] }""")).StatusCode);

    private Task<HttpResponseMessage> Put(int userId, string body) => api.SendAsync(HttpMethod.Put, userId, "/categories/order", body);

    private static List<string?> Names(System.Text.Json.JsonElement list) =>
        list.EnumerateArray().Select(c => c.GetProperty("name").GetString()).ToList();
}
