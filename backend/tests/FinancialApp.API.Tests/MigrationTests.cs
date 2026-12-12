using FinancialApp.DB;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Testcontainers.PostgreSql;

namespace FinancialApp.API.Tests;

/// <summary>
/// Sprint 4 migrations on their own throwaway database, so rolling back cannot disturb the other tests:
/// they run on an empty database, can be rolled back, and run again without errors.
/// </summary>
public class MigrationTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public Task InitializeAsync() => _db.StartAsync();
    public Task DisposeAsync() => _db.DisposeAsync().AsTask();

    // --- T3FIN-180: plans and plan items --------------------------------------------------------------

    [Fact]
    public async Task CreatePlans_OnAnEmptyDatabase_BothTablesExist_RollBack_AndRunAgain()
    {
        await using var db = Context();
        await db.Database.MigrateAsync();
        Assert.True(await TableExistsAsync("plans"));
        Assert.True(await TableExistsAsync("plan_items"));

        await MigrateToAsync(db, "AddUserPrimaryCurrency");
        Assert.False(await TableExistsAsync("plans"));
        Assert.False(await TableExistsAsync("plan_items"));

        await db.Database.MigrateAsync();
        Assert.True(await TableExistsAsync("plans"));
        Assert.True(await TableExistsAsync("plan_items"));
    }

    [Fact]
    public async Task PlanItemAmount_IsAnExactDecimal_18_2()
    {
        await using var db = Context();
        await db.Database.MigrateAsync();

        var (precision, scale, nullable) = await ColumnAsync("plan_items", "amount");

        Assert.Equal((18, 2, true), (precision, scale, nullable));
    }

    // --- T3FIN-201: savings target on the plan ------------------------------------------------------------

    [Fact]
    public async Task AddPlanSavingsTarget_OnADatabaseWithPlans_TheColumnExists_RollBack_AndRunAgain()
    {
        await using var db = Context();
        await MigrateToAsync(db, "CreatePlans");
        Assert.True(await TableExistsAsync("plans"));
        Assert.False(await ColumnExistsAsync("plans", "savings_target"));

        await db.Database.MigrateAsync();
        Assert.True(await ColumnExistsAsync("plans", "savings_target"));
        Assert.Equal((18, 2, true), await ColumnAsync("plans", "savings_target"));

        await MigrateToAsync(db, "CreatePlans");
        Assert.False(await ColumnExistsAsync("plans", "savings_target"));

        await db.Database.MigrateAsync();
        Assert.True(await ColumnExistsAsync("plans", "savings_target"));
    }

    [Fact]
    public async Task SavingsTarget_CannotBeNegative()
    {
        await using var db = Context();
        await db.Database.MigrateAsync();
        var userId = await ScalarAsync<int>("INSERT INTO users (email) VALUES ('a@test.local') RETURNING id");

        await ScalarAsync<int>($"INSERT INTO plans (user_id, month, savings_target) VALUES ({userId}, '2026-12-01', 0) RETURNING id");
        var e = await Assert.ThrowsAsync<PostgresException>(() =>
            ScalarAsync<int>($"INSERT INTO plans (user_id, month, savings_target) VALUES ({userId}, '2027-01-01', -0.01) RETURNING id"));

        Assert.Equal("ck_plans_savings_target", e.ConstraintName);
    }

    // --- T3FIN-233: order of categories ------------------------------------------------------------------------

    [Fact]
    public async Task AddCategorySortOrder_ExistingCategoriesGetTheOrderOfCreation_RollBack_AndRunAgain()
    {
        await using var db = Context();
        await MigrateToAsync(db, "AddAuthTokenLastUsedAt");
        var first = await ScalarAsync<int>("INSERT INTO users (email) VALUES ('first@test.local') RETURNING id");
        var second = await ScalarAsync<int>("INSERT INTO users (email) VALUES ('second@test.local') RETURNING id");
        foreach (var (user, name) in new[] { (first, "Rent"), (second, "Other"), (first, "Food"), (first, "Apples") })
            await ScalarAsync<int>($"INSERT INTO categories (user_id, name, icon, kind) VALUES ({user}, '{name}', 'x', 'expense') RETURNING id");

        await db.Database.MigrateAsync();
        Assert.Equal("Rent=1,Food=2,Apples=3", await OrderAsync(first));
        Assert.Equal("Other=1", await OrderAsync(second));

        await MigrateToAsync(db, "AddAuthTokenLastUsedAt");
        Assert.False(await ColumnExistsAsync("categories", "sort_order"));

        await db.Database.MigrateAsync();
        Assert.Equal("Rent=1,Food=2,Apples=3", await OrderAsync(first));
    }

    private Task<string> OrderAsync(int userId) => ScalarAsync<string>(
        $"SELECT string_agg(name || '=' || sort_order, ',' ORDER BY sort_order) FROM categories WHERE user_id = {userId}");

    private async Task<bool> ColumnExistsAsync(string table, string column) =>
        await ScalarAsync<long>(
            $"SELECT count(*) FROM information_schema.columns WHERE table_name = '{table}' AND column_name = '{column}'") == 1;

    private AppDbContext Context() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    /// <summary>Rolls back to the end of the migration whose name ends with <paramref name="name"/>.</summary>
    private static async Task MigrateToAsync(AppDbContext db, string name)
    {
        var id = db.Database.GetMigrations().Single(m => m.EndsWith("_" + name));
        await db.GetService<IMigrator>().MigrateAsync(id);
    }

    private async Task<bool> TableExistsAsync(string table) =>
        await ScalarAsync<long>($"SELECT count(*) FROM information_schema.tables WHERE table_name = '{table}'") == 1;

    private async Task<(int Precision, int Scale, bool Nullable)> ColumnAsync(string table, string column)
    {
        await using var connection = new NpgsqlConnection(_db.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT numeric_precision, numeric_scale, is_nullable FROM information_schema.columns " +
            $"WHERE table_name = '{table}' AND column_name = '{column}'", connection);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync(), $"{table}.{column} does not exist");
        return (reader.GetInt32(0), reader.GetInt32(1), reader.GetString(2) == "YES");
    }

    private async Task<T> ScalarAsync<T>(string sql)
    {
        await using var connection = new NpgsqlConnection(_db.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync())!;
    }
}
