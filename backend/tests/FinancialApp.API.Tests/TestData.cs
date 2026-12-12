using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FinancialApp.DAL.Repositories;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Time.Testing;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinancialApp.API.Tests;

/// <summary>Short ways to prepare data through the API (or the database where the API refuses, like old months).</summary>
public static class TestData
{
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);
    public static string ThisMonth => Today.ToString("yyyy-MM");

    /// <summary>The same app and database, but with the clock at <paramref name="now"/> (it only moves when advanced).</summary>
    public static (WebApplicationFactory<Program> App, FakeTimeProvider Clock) WithClock(this ApiFactory api, DateTimeOffset now)
    {
        var clock = new FakeTimeProvider(now);
        var app = api.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(clock)));
        return (app, clock);
    }

    public static Task<HttpResponseMessage> SendAsync(this WebApplicationFactory<Program> app, HttpMethod method, int? userId,
        string url, string? json = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (json is not null) request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        if (userId is not null) request.Headers.Add(TestAuthHandler.UserHeader, userId.ToString());
        return app.CreateClient().SendAsync(request);
    }

    public static Task<HttpResponseMessage> SendAsync(this ApiFactory api, HttpMethod method, int? userId, string url, string? json = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (json is not null) request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        return api.ClientFor(userId?.ToString()).SendAsync(request);
    }

    public static async Task<JsonElement> GetJsonAsync(this ApiFactory api, int userId, string url)
    {
        var response = await api.ClientFor(userId.ToString()).GetAsync(url);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<JsonElement> JsonAsync(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<int> PostForIdAsync(ApiFactory api, int userId, string url, string json)
    {
        var response = await api.SendAsync(HttpMethod.Post, userId, url, json);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"POST {url} answered {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.JsonAsync()).GetProperty("id").GetInt32();
    }

    public static Task<int> CreateWalletAsync(this ApiFactory api, int userId, string name, string currency = "RUB", decimal balance = 0) =>
        PostForIdAsync(api, userId, "/wallets",
            JsonSerializer.Serialize(new { name, type = "cash", currency, startingBalance = balance }));

    public static Task<int> CreateCategoryAsync(this ApiFactory api, int userId, string name, string kind = "expense") =>
        PostForIdAsync(api, userId, "/categories", JsonSerializer.Serialize(new { name, icon = "🍔", kind }));

    public static Task<int> CreateSubcategoryAsync(this ApiFactory api, int userId, int parentId, string name) =>
        PostForIdAsync(api, userId, $"/categories/{parentId}/subcategories", JsonSerializer.Serialize(new { name }));

    public static Task<int> AddExpenseAsync(this ApiFactory api, int userId, int walletId, decimal amount,
        int? categoryId = null, int? subcategoryId = null, DateOnly? date = null) =>
        PostForIdAsync(api, userId, "/operations", JsonSerializer.Serialize(new
        {
            title = "Expense", walletId, amount, type = "expense", categoryId, subcategoryId,
            date = (date ?? Today).ToString("yyyy-MM-dd"),
        }));

    public static Task<int> AddIncomeAsync(this ApiFactory api, int userId, int walletId, decimal amount,
        int? categoryId = null, DateOnly? date = null) =>
        PostForIdAsync(api, userId, "/operations", JsonSerializer.Serialize(new
        {
            title = "Income", walletId, amount, type = "income", categoryId, date = (date ?? Today).ToString("yyyy-MM-dd"),
        }));

    public static Task<int> AddTransferAsync(this ApiFactory api, int userId, int walletId, int toWalletId, decimal amount) =>
        PostForIdAsync(api, userId, "/operations/transfers",
            JsonSerializer.Serialize(new { title = "Transfer", walletId, toWalletId, amount }));

    /// <summary>Saves an operation straight into the database, e.g. one dated in a closed month that the API refuses.</summary>
    public static Task<int> InsertOperationAsync(this ApiFactory api, int walletId, string type, decimal amount, DateOnly date,
        int? categoryId = null, int? subcategoryId = null, int? toWalletId = null) =>
        api.QueryDbAsync(async db =>
        {
            var operation = new Operation
            {
                WalletId = walletId,
                ToWalletId = toWalletId,
                Type = type,
                Title = type,
                Amount = amount,
                OccurredAt = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                CategoryId = categoryId,
                SubcategoryId = subcategoryId,
                IsMandatory = type == OperationTypes.Expense ? false : null,
            };
            db.Operations.Add(operation);
            await db.SaveChangesAsync();
            return operation.Id;
        });

    public static async Task SetPrimaryCurrencyAsync(this ApiFactory api, int userId, string currency)
    {
        var response = await api.SendAsync(HttpMethod.Put, userId, "/users/me/primary-currency",
            JsonSerializer.Serialize(new { primaryCurrency = currency }));
        response.EnsureSuccessStatusCode();
    }

    /// <summary>
    /// Saves the rates of one day the way the nightly job does (per 1 USD). Rates are shared by all users, so each test
    /// sets the rates it needs. With USD = 1 and RUB = 100, one EUR = 1 is 100 RUB.
    /// </summary>
    public static async Task SaveRatesAsync(this ApiFactory api, DateOnly date, IReadOnlyDictionary<string, decimal> rates)
    {
        using var scope = api.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IExchangeRateRepository>().SaveRatesAsync(date, rates);
    }

    /// <summary>Today's rates with USD = 1, EUR = 1 and RUB = 100 (so 1 EUR = 100 RUB), and no other currency.</summary>
    public static async Task UseSimpleRatesAsync(this ApiFactory api, decimal rubPerEur = 100m)
    {
        await api.ClearRatesAsync();
        await api.SaveRatesAsync(Today, new Dictionary<string, decimal> { ["USD"] = 1m, ["EUR"] = 1m, ["RUB"] = rubPerEur });
    }

    public static Task ClearRatesAsync(this ApiFactory api) =>
        api.QueryDbAsync(db => db.ExchangeRates.ExecuteDeleteAsync());
}
