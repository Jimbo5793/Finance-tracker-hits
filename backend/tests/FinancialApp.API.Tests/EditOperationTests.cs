using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FinancialApp.BLL.Services;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.API.Tests;

/// <summary>PUT /operations/{id} changes an income or expense (T3FIN-152), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class EditOperationTests(ApiFactory api)
{
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);
    private static DateOnly FirstOfMonth => new(Today.Year, Today.Month, 1);

    // --- Check 1: amount and comment -------------------------------------------------------------

    [Fact]
    public async Task Put_ChangesAmountAndComment_AndTheBalanceIs5Lower()
    {
        var userId = await api.CreateUserAsync();
        var wallet = await CreateWalletAsync(userId, 100);
        var id = await CreateOperationAsync(userId, $$"""{ "title": "Lunch", "walletId": {{wallet}}, "amount": 30, "comment": "old" }""");
        Assert.Equal(70m, await BalanceAsync(userId, wallet));

        var response = await PutAsync(userId, id, $$"""{ "title": "Lunch", "walletId": {{wallet}}, "amount": 35, "comment": "with dessert" }""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var read = await GetAsync(userId, id);
        Assert.Equal(35m, read.GetProperty("amount").GetDecimal());
        Assert.Equal("with dessert", read.GetProperty("comment").GetString());
        Assert.Equal("expense", read.GetProperty("type").GetString());
        Assert.Equal(65m, await BalanceAsync(userId, wallet));
    }

    [Fact]
    public async Task Put_ReturnsTheChangedOperation_AndSavesAllValues()
    {
        var userId = await api.CreateUserAsync();
        var wallet = await CreateWalletAsync(userId);
        var food = await CreateCategoryAsync(userId, "Food", "expense");
        var id = await CreateOperationAsync(userId, $$"""{ "title": "Lunch", "walletId": {{wallet}}, "amount": 30 }""");
        var date = Iso(FirstOfMonth);

        var response = await PutAsync(userId, id, $$"""
            { "title": "  Dinner  ", "walletId": {{wallet}}, "amount": 40, "date": "{{date}}",
              "categoryId": {{food}}, "mandatory": true, "taxAmount": 4 }
            """);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<JsonElement>());
        Assert.Equal(id, body.GetProperty("id").GetInt32());
        Assert.Equal("Dinner", body.GetProperty("title").GetString());

        var saved = await api.QueryDbAsync(db => db.Operations.AsNoTracking().SingleAsync(o => o.Id == id));
        Assert.Equal("Dinner", saved.Title);
        Assert.Equal(40m, saved.Amount);
        Assert.Equal(FirstOfMonth, DateOnly.FromDateTime(saved.OccurredAt));
        Assert.Equal(food, saved.CategoryId);
        Assert.True(saved.IsMandatory);
        Assert.Equal(4m, saved.TaxAmount);
        Assert.Null(saved.Comment); // not sent, so removed: PUT replaces the values
    }

    [Fact]
    public async Task Put_WithoutTypeAndDate_KeepsTheOperationsOwnTypeAndDate()
    {
        var userId = await api.CreateUserAsync();
        var wallet = await CreateWalletAsync(userId, 100);
        var date = Iso(FirstOfMonth);
        var id = await CreateOperationAsync(userId,
            $$"""{ "title": "Salary", "walletId": {{wallet}}, "type": "income", "amount": 50, "date": "{{date}}" }""");

        await PutAsync(userId, id, $$"""{ "title": "Salary", "walletId": {{wallet}}, "amount": 60 }""");

        var read = await GetAsync(userId, id);
        Assert.Equal("income", read.GetProperty("type").GetString());
        Assert.Equal(date, read.GetProperty("date").GetString());
        Assert.Equal(160m, await BalanceAsync(userId, wallet));
    }

    [Fact]
    public async Task Put_CanTurnAnExpenseIntoAnIncome()
    {
        var userId = await api.CreateUserAsync();
        var wallet = await CreateWalletAsync(userId, 100);
        var id = await CreateOperationAsync(userId, $$"""{ "title": "Refund", "walletId": {{wallet}}, "amount": 20 }""");

        await PutAsync(userId, id, $$"""{ "title": "Refund", "walletId": {{wallet}}, "type": "income", "amount": 20 }""");

        Assert.Equal(120m, await BalanceAsync(userId, wallet));
        var saved = await api.QueryDbAsync(db => db.Operations.AsNoTracking().SingleAsync(o => o.Id == id));
        Assert.Null(saved.IsMandatory); // incomes have no mandatory flag
    }

    // --- Check 2: another wallet --------------------------------------------------------------------

    [Fact]
    public async Task Put_ToAnotherWallet_RaisesTheOldWalletAndLowersTheNewOne()
    {
        var userId = await api.CreateUserAsync();
        var oldWallet = await CreateWalletAsync(userId, 100);
        var newWallet = await CreateWalletAsync(userId, 100);
        var id = await CreateOperationAsync(userId, $$"""{ "title": "Lunch", "walletId": {{oldWallet}}, "amount": 30 }""");

        var response = await PutAsync(userId, id, $$"""{ "title": "Lunch", "walletId": {{newWallet}}, "amount": 30 }""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(100m, await BalanceAsync(userId, oldWallet));
        Assert.Equal(70m, await BalanceAsync(userId, newWallet));
    }

    [Fact]
    public async Task Put_ToAnotherUsersWallet_Returns404_AndChangesNothing()
    {
        var userId = await api.CreateUserAsync();
        var wallet = await CreateWalletAsync(userId);
        var othersWallet = await CreateWalletAsync(await api.CreateUserAsync());
        var id = await CreateOperationAsync(userId, $$"""{ "title": "Lunch", "walletId": {{wallet}}, "amount": 30 }""");

        var response = await PutAsync(userId, id, $$"""{ "title": "Lunch", "walletId": {{othersWallet}}, "amount": 30 }""");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Wallet not found.", await TitleAsync(response));
        Assert.Equal(wallet, (await GetAsync(userId, id)).GetProperty("walletId").GetInt32());
    }

    // --- Check 3: wrong values ------------------------------------------------------------------------

    public static TheoryData<string, string> WrongBodies()
    {
        var lastMonth = Iso(FirstOfMonth.AddMonths(-1));
        // {wallet}, {incomeCat} are replaced in the test
        return new TheoryData<string, string>
        {
            { "date", $$"""{ "title": "Lunch", "walletId": {wallet}, "amount": 35, "date": "{{lastMonth}}" }""" },
            { "amount", """{ "title": "Lunch", "walletId": {wallet}, "amount": 0 }""" },
            { "categoryId", """{ "title": "Lunch", "walletId": {wallet}, "amount": 35, "categoryId": {incomeCat} }""" },
            { "title", """{ "walletId": {wallet}, "amount": 35 }""" },
            { "type", """{ "title": "Lunch", "walletId": {wallet}, "type": "transfer", "amount": 35 }""" },
            { "walletId", """{ "title": "Lunch", "amount": 35 }""" },
        };
    }

    [Theory]
    [MemberData(nameof(WrongBodies))]
    public async Task WrongValue_Returns400NamingTheField_AndChangesNothing(string field, string body)
    {
        var userId = await api.CreateUserAsync();
        var wallet = await CreateWalletAsync(userId, 100);
        var incomeCat = await CreateCategoryAsync(userId, "Salary", "income");
        var id = await CreateOperationAsync(userId, $$"""{ "title": "Lunch", "walletId": {{wallet}}, "amount": 30 }""");
        var before = await api.QueryDbAsync(db => db.Operations.AsNoTracking().SingleAsync(o => o.Id == id));

        var response = await PutAsync(userId, id, body
            .Replace("{wallet}", wallet.ToString())
            .Replace("{incomeCat}", incomeCat.ToString()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([field], await ErrorFieldsAsync(response));
        var after = await api.QueryDbAsync(db => db.Operations.AsNoTracking().SingleAsync(o => o.Id == id));
        Assert.Equivalent(before, after);
        Assert.Equal(70m, await BalanceAsync(userId, wallet));
        Assert.Equal(0, await UpdateAuditCountAsync(id));
    }

    // --- Check 4: operation of last month ----------------------------------------------------------------

    [Fact]
    public async Task OperationOfLastMonth_ReturnsThePreviousMonthsMessage_AndChangesNothing()
    {
        var userId = await api.CreateUserAsync();
        var wallet = await CreateWalletAsync(userId);
        var id = await InsertOperationAsync(wallet, FirstOfMonth.AddDays(-1));

        var response = await PutAsync(userId, id, $$"""{ "title": "Lunch", "walletId": {{wallet}}, "amount": 35 }""");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(OperationService.PreviousMonthMessage, await TitleAsync(response));
        Assert.Equal(30m, (await GetAsync(userId, id)).GetProperty("amount").GetDecimal());
    }

    // --- Check 5: transfer ----------------------------------------------------------------------------------

    [Fact]
    public async Task Transfer_SaysTransfersCannotBeEdited()
    {
        var userId = await api.CreateUserAsync();
        var from = await CreateWalletAsync(userId, 100);
        var to = await CreateWalletAsync(userId);
        var transfer = await api.ClientFor(userId.ToString()).PostAsync("/operations/transfers",
            Json($$"""{ "title": "Savings", "walletId": {{from}}, "toWalletId": {{to}}, "amount": 10 }"""));
        Assert.Equal(HttpStatusCode.Created, transfer.StatusCode);
        var id = (await transfer.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var response = await PutAsync(userId, id, $$"""{ "title": "Savings", "walletId": {{from}}, "amount": 20 }""");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Transfers cannot be edited.", await TitleAsync(response));
        Assert.Equal(10m, (await GetAsync(userId, id)).GetProperty("amount").GetDecimal());
    }

    // --- Check 6: another user's operation ---------------------------------------------------------------------

    [Fact]
    public async Task OperationOfAnotherUser_IsNotFound_AndNotChanged()
    {
        var owner = await api.CreateUserAsync();
        var wallet = await CreateWalletAsync(owner);
        var id = await CreateOperationAsync(owner, $$"""{ "title": "Lunch", "walletId": {{wallet}}, "amount": 30 }""");
        var me = await api.CreateUserAsync();
        var myWallet = await CreateWalletAsync(me);

        var response = await PutAsync(me, id, $$"""{ "title": "Mine now", "walletId": {{myWallet}}, "amount": 1 }""");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Operation not found.", await TitleAsync(response));
        Assert.Equal(30m, (await GetAsync(owner, id)).GetProperty("amount").GetDecimal());
        Assert.Equal(HttpStatusCode.NotFound, (await api.ClientFor(me.ToString()).GetAsync($"/operations/{id}")).StatusCode);
    }

    [Fact]
    public async Task OperationThatDoesNotExist_IsNotFound()
    {
        var userId = await api.CreateUserAsync();
        var wallet = await CreateWalletAsync(userId);

        var response = await PutAsync(userId, 13999999, $$"""{ "title": "Lunch", "walletId": {{wallet}}, "amount": 30 }""");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task WithoutToken_ReturnsUnauthorized()
    {
        var response = await api.ClientFor(null).PutAsync("/operations/13000001", Json("{}"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // --- Check 7: audit log ----------------------------------------------------------------------------------------

    [Fact]
    public async Task AuditLog_HasTheOldAndTheNewValues()
    {
        var userId = await api.CreateUserAsync();
        var oldWallet = await CreateWalletAsync(userId);
        var newWallet = await CreateWalletAsync(userId);
        var id = await CreateOperationAsync(userId, $$"""{ "title": "Lunch", "walletId": {{oldWallet}}, "amount": 30, "comment": "old" }""");

        await PutAsync(userId, id, $$"""{ "title": "Dinner", "walletId": {{newWallet}}, "amount": 35, "comment": "new" }""");

        var entry = await api.QueryDbAsync(db =>
            db.AuditLog.SingleAsync(a => a.EntityType == "operation" && a.EntityId == id && a.Action == AuditActions.OperationUpdated));
        Assert.Equal(userId, entry.UserId);
        using var data = JsonDocument.Parse(entry.Data);
        var (oldValues, newValues) = (data.RootElement.GetProperty("old"), data.RootElement.GetProperty("new"));
        Assert.Equal(30m, oldValues.GetProperty("amount").GetDecimal());
        Assert.Equal(35m, newValues.GetProperty("amount").GetDecimal());
        Assert.Equal("old", oldValues.GetProperty("comment").GetString());
        Assert.Equal("new", newValues.GetProperty("comment").GetString());
        Assert.Equal("Lunch", oldValues.GetProperty("title").GetString());
        Assert.Equal("Dinner", newValues.GetProperty("title").GetString());
        Assert.Equal(oldWallet, oldValues.GetProperty("walletId").GetInt32());
        Assert.Equal(newWallet, newValues.GetProperty("walletId").GetInt32());
    }

    // --- Helpers -------------------------------------------------------------------------------------------------------

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    private Task<HttpResponseMessage> PutAsync(int userId, int id, string json) =>
        api.ClientFor(userId.ToString()).PutAsync($"/operations/{id}", Json(json));

    private async Task<JsonElement> GetAsync(int userId, int id)
    {
        var response = await api.ClientFor(userId.ToString()).GetAsync($"/operations/{id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task<int> CreateOperationAsync(int userId, string json)
    {
        var response = await api.ClientFor(userId.ToString()).PostAsync("/operations", Json(json));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    /// <summary>An expense of 30 on the given day, written straight into the database (POST only allows this month).</summary>
    private Task<int> InsertOperationAsync(int walletId, DateOnly date) => api.QueryDbAsync(async db =>
    {
        var operation = new Operation
        {
            WalletId = walletId,
            Type = OperationTypes.Expense,
            Title = "Lunch",
            Amount = 30,
            IsMandatory = false,
            OccurredAt = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
        };
        db.Operations.Add(operation);
        await db.SaveChangesAsync();
        return operation.Id;
    });

    private async Task<int> CreateWalletAsync(int userId, decimal startingBalance = 0)
    {
        var response = await api.ClientFor(userId.ToString()).PostAsync("/wallets", Json(
            $$"""{ "type": "cash", "currency": "EUR", "startingBalance": {{startingBalance.ToString(CultureInfo.InvariantCulture)}} }"""));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private async Task<int> CreateCategoryAsync(int userId, string name, string kind)
    {
        var response = await api.ClientFor(userId.ToString()).PostAsync("/categories",
            Json($$"""{ "name": "{{name}}", "icon": "🏷️", "kind": "{{kind}}" }"""));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private async Task<decimal> BalanceAsync(int userId, int walletId)
    {
        var wallets = await api.ClientFor(userId.ToString()).GetFromJsonAsync<List<JsonElement>>("/wallets");
        return wallets!.Single(w => w.GetProperty("id").GetInt32() == walletId).GetProperty("balance").GetDecimal();
    }

    private Task<int> UpdateAuditCountAsync(int id) => api.QueryDbAsync(db =>
        db.AuditLog.CountAsync(a => a.EntityType == "operation" && a.EntityId == id && a.Action == AuditActions.OperationUpdated));

    private static async Task<string?> TitleAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString();

    private static async Task<string[]> ErrorFieldsAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray();
    }
}
