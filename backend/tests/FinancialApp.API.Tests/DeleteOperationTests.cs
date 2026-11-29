using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FinancialApp.BLL.Services;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialApp.API.Tests;

/// <summary>DELETE /operations/{id} (T3FIN-154), one test per check.</summary>
[Collection(ApiCollection.Name)]
public class DeleteOperationTests(ApiFactory api)
{
    private static DateOnly FirstOfMonth
    {
        get
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            return new DateOnly(today.Year, today.Month, 1);
        }
    }

    // --- Check 1: expense ------------------------------------------------------------------------

    [Fact]
    public async Task DeleteExpense_BalanceIs100Again()
    {
        var userId = await api.CreateUserAsync();
        var wallet = await CreateWalletAsync(userId, 100);
        var id = await CreateAsync(userId, "/operations", $$"""{ "title": "Lunch", "walletId": {{wallet}}, "amount": 30 }""");
        Assert.Equal(70m, await BalanceAsync(userId, wallet));

        var response = await DeleteAsync(userId, id);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(100m, await BalanceAsync(userId, wallet));
        Assert.False(await ExistsAsync(id));
        Assert.Equal(HttpStatusCode.NotFound, (await api.ClientFor(userId.ToString()).GetAsync($"/operations/{id}")).StatusCode);
    }

    [Fact]
    public async Task DeleteIncome_BalanceIsBackToo()
    {
        var userId = await api.CreateUserAsync();
        var wallet = await CreateWalletAsync(userId, 100);
        var id = await CreateAsync(userId, "/operations", $$"""{ "title": "Salary", "walletId": {{wallet}}, "type": "income", "amount": 50 }""");

        await DeleteAsync(userId, id);

        Assert.Equal(100m, await BalanceAsync(userId, wallet));
    }

    // --- Check 2: transfer ---------------------------------------------------------------------------

    [Fact]
    public async Task DeleteTransfer_BothWalletsHaveTheirOldBalancesAgain()
    {
        var userId = await api.CreateUserAsync();
        var from = await CreateWalletAsync(userId, 100);
        var to = await CreateWalletAsync(userId, 20);
        var id = await CreateAsync(userId, "/operations/transfers",
            $$"""{ "title": "Savings", "walletId": {{from}}, "toWalletId": {{to}}, "amount": 30 }""");
        Assert.Equal(70m, await BalanceAsync(userId, from));
        Assert.Equal(50m, await BalanceAsync(userId, to));

        var response = await DeleteAsync(userId, id);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(100m, await BalanceAsync(userId, from));
        Assert.Equal(20m, await BalanceAsync(userId, to));
    }

    // --- Check 3: operation of last month ----------------------------------------------------------------

    [Fact]
    public async Task OperationOfLastMonth_ReturnsThePreviousMonthsMessage_AndStays()
    {
        var userId = await api.CreateUserAsync();
        var wallet = await CreateWalletAsync(userId, 100);
        var id = await InsertExpenseAsync(wallet, FirstOfMonth.AddDays(-1));

        var response = await DeleteAsync(userId, id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(OperationService.PreviousMonthMessage, await TitleAsync(response));
        Assert.True(await ExistsAsync(id));
        Assert.Equal(70m, await BalanceAsync(userId, wallet));
        Assert.Equal(0, await DeleteAuditCountAsync(id));
    }

    // --- Check 4: another user's operation --------------------------------------------------------------

    [Fact]
    public async Task OperationOfAnotherUser_IsNotFound_AndStays()
    {
        var owner = await api.CreateUserAsync();
        var wallet = await CreateWalletAsync(owner);
        var id = await CreateAsync(owner, "/operations", $$"""{ "title": "Lunch", "walletId": {{wallet}}, "amount": 30 }""");
        var me = await api.CreateUserAsync();

        var response = await DeleteAsync(me, id);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Operation not found.", await TitleAsync(response));
        Assert.True(await ExistsAsync(id));
    }

    [Fact]
    public async Task DeletingTwice_TheSecondTimeIsNotFound()
    {
        var userId = await api.CreateUserAsync();
        var wallet = await CreateWalletAsync(userId);
        var id = await CreateAsync(userId, "/operations", $$"""{ "title": "Lunch", "walletId": {{wallet}}, "amount": 30 }""");
        await DeleteAsync(userId, id);

        var again = await DeleteAsync(userId, id);

        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Equal(1, await DeleteAuditCountAsync(id));
    }

    [Fact]
    public async Task WithoutToken_ReturnsUnauthorized()
    {
        var response = await api.ClientFor(null).DeleteAsync("/operations/13000001");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // --- Check 5: audit log ----------------------------------------------------------------------------------

    [Fact]
    public async Task AuditLog_HasAnEntryForEachDeletedOperation_WithItsValues()
    {
        var userId = await api.CreateUserAsync();
        var from = await CreateWalletAsync(userId, 100);
        var to = await CreateWalletAsync(userId);
        var expense = await CreateAsync(userId, "/operations",
            $$"""{ "title": "Lunch", "walletId": {{from}}, "amount": 30, "comment": "with soup" }""");
        var transfer = await CreateAsync(userId, "/operations/transfers",
            $$"""{ "title": "Savings", "walletId": {{from}}, "toWalletId": {{to}}, "amount": 10 }""");

        await DeleteAsync(userId, expense);
        await DeleteAsync(userId, transfer);

        var entries = await api.QueryDbAsync(db => db.AuditLog.AsNoTracking()
            .Where(a => a.Action == AuditActions.OperationDeleted && (a.EntityId == expense || a.EntityId == transfer))
            .OrderBy(a => a.Id).ToListAsync());
        Assert.Equal([expense, transfer], entries.Select(e => e.EntityId));
        Assert.All(entries, e => Assert.Equal(userId, e.UserId));
        Assert.All(entries, e => Assert.Equal("operation", e.EntityType));

        using var first = JsonDocument.Parse(entries[0].Data);
        Assert.Equal("Lunch", first.RootElement.GetProperty("title").GetString());
        Assert.Equal(30m, first.RootElement.GetProperty("amount").GetDecimal());
        Assert.Equal("with soup", first.RootElement.GetProperty("comment").GetString());
        Assert.Equal(from, first.RootElement.GetProperty("walletId").GetInt32());

        using var second = JsonDocument.Parse(entries[1].Data);
        Assert.Equal("transfer", second.RootElement.GetProperty("type").GetString());
        Assert.Equal(to, second.RootElement.GetProperty("toWalletId").GetInt32());
    }

    // --- Helpers ---------------------------------------------------------------------------------------------

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    private Task<HttpResponseMessage> DeleteAsync(int userId, int id) =>
        api.ClientFor(userId.ToString()).DeleteAsync($"/operations/{id}");

    private async Task<int> CreateAsync(int userId, string path, string json)
    {
        var response = await api.ClientFor(userId.ToString()).PostAsync(path, Json(json));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    /// <summary>An expense of 30 on the given day, written straight into the database (POST only allows this month).</summary>
    private Task<int> InsertExpenseAsync(int walletId, DateOnly date) => api.QueryDbAsync(async db =>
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

    private async Task<decimal> BalanceAsync(int userId, int walletId)
    {
        var wallets = await api.ClientFor(userId.ToString()).GetFromJsonAsync<List<JsonElement>>("/wallets");
        return wallets!.Single(w => w.GetProperty("id").GetInt32() == walletId).GetProperty("balance").GetDecimal();
    }

    private Task<bool> ExistsAsync(int id) => api.QueryDbAsync(db => db.Operations.AnyAsync(o => o.Id == id));

    private Task<int> DeleteAuditCountAsync(int id) => api.QueryDbAsync(db =>
        db.AuditLog.CountAsync(a => a.EntityType == "operation" && a.EntityId == id && a.Action == AuditActions.OperationDeleted));

    private static async Task<string?> TitleAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString();
}
