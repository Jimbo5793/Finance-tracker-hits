using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinancialApp.API.Tests;

/// <summary>The rules of the plans and plan_items tables (T3FIN-180). The migration itself is in <see cref="MigrationTests"/>.</summary>
[Collection(ApiCollection.Name)]
public class PlanTablesTests(ApiFactory api)
{
    private static readonly DateOnly Month = new(2026, 12, 1);

    // --- Check 2: one plan per user and month ----------------------------------------------------------

    [Fact]
    public async Task SecondPlanForTheSameMonth_IsRefusedByTheDatabase()
    {
        var userId = await api.CreateUserAsync();
        await AddPlanAsync(userId, Month);

        var e = await Assert.ThrowsAsync<DbUpdateException>(() => AddPlanAsync(userId, Month));

        Assert.Equal("ux_plans_user_month", Assert.IsType<PostgresException>(e.InnerException).ConstraintName);
    }

    [Fact]
    public async Task OtherMonthsAndOtherUsers_AreFine()
    {
        var userId = await api.CreateUserAsync();
        await AddPlanAsync(userId, Month);
        await AddPlanAsync(userId, Month.AddMonths(1));
        await AddPlanAsync(await api.CreateUserAsync(), Month);
    }

    [Fact]
    public async Task Month_MustBeTheFirstDay()
    {
        var userId = await api.CreateUserAsync();

        var e = await Assert.ThrowsAsync<DbUpdateException>(() => AddPlanAsync(userId, new DateOnly(2026, 12, 2)));

        Assert.Equal("ck_plans_month_first_day", Assert.IsType<PostgresException>(e.InnerException).ConstraintName);
    }

    // --- Check 3: category and an exact, non-negative amount; 0 allowed ------------------------------------

    [Theory]
    [InlineData("10000.55")]
    [InlineData("0")]
    [InlineData("9999999999999999.99")]
    public async Task Amount_IsStoredExactly(string value)
    {
        var amount = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        var (userId, category) = await UserWithCategoryAsync();
        var plan = await AddPlanAsync(userId, Month);

        var id = await AddItemAsync(plan, category, amount);

        var saved = await api.QueryDbAsync(db => db.PlanItems.AsNoTracking().SingleAsync(i => i.Id == id));
        Assert.Equal(amount, saved.Amount);
        Assert.Equal(category, saved.CategoryId);
    }

    [Fact]
    public async Task NegativeAmount_IsRefusedByTheDatabase()
    {
        var (userId, category) = await UserWithCategoryAsync();
        var plan = await AddPlanAsync(userId, Month);

        var e = await Assert.ThrowsAsync<DbUpdateException>(() => AddItemAsync(plan, category, -0.01m));

        Assert.Equal("ck_plan_items_amount", Assert.IsType<PostgresException>(e.InnerException).ConstraintName);
    }

    [Fact]
    public async Task SameCategoryTwiceInAPlan_IsRefusedByTheDatabase()
    {
        var (userId, category) = await UserWithCategoryAsync();
        var plan = await AddPlanAsync(userId, Month);
        await AddItemAsync(plan, category, 1);

        var e = await Assert.ThrowsAsync<DbUpdateException>(() => AddItemAsync(plan, category, 2));

        Assert.Equal("ux_plan_items_plan_category", Assert.IsType<PostgresException>(e.InnerException).ConstraintName);
    }

    // --- Check 4: empty is not 0 ------------------------------------------------------------------------------

    [Fact]
    public async Task EmptyAmount_IsStoredAsNull_NotAs0()
    {
        var (userId, food) = await UserWithCategoryAsync();
        var transport = await api.CreateCategoryAsync(userId, "Transport");
        var plan = await AddPlanAsync(userId, Month);
        var empty = await AddItemAsync(plan, food, null);
        var zero = await AddItemAsync(plan, transport, 0);

        var nulls = await api.QueryDbAsync(db => db.Database
            .SqlQueryRaw<int>($"SELECT id AS \"Value\" FROM plan_items WHERE plan_id = {plan} AND amount IS NULL").ToListAsync());

        Assert.Equal([empty], nulls);
        Assert.DoesNotContain(zero, nulls);
    }

    private async Task<(int UserId, int CategoryId)> UserWithCategoryAsync()
    {
        var userId = await api.CreateUserAsync();
        return (userId, await api.CreateCategoryAsync(userId, "Food"));
    }

    private Task<int> AddPlanAsync(int userId, DateOnly month) => api.QueryDbAsync(async db =>
    {
        var plan = new Plan { UserId = userId, Month = month };
        db.Plans.Add(plan);
        await db.SaveChangesAsync();
        return plan.Id;
    });

    private Task<int> AddItemAsync(int planId, int categoryId, decimal? amount) => api.QueryDbAsync(async db =>
    {
        var item = new PlanItem { PlanId = planId, CategoryId = categoryId, Amount = amount };
        db.PlanItems.Add(item);
        await db.SaveChangesAsync();
        return item.Id;
    });
}
