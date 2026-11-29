using FinancialApp.BLL.Services;
using FinancialApp.DB;
using FinancialApp.DB.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Testcontainers.PostgreSql;

namespace FinancialApp.API.Tests;

/// <summary>
/// Starts the real API against a throwaway Postgres in Docker, with all migrations applied.
/// Needs Docker running (Docker Desktop / OrbStack locally; GitHub's ubuntu runners have it).
/// Login is replaced by <see cref="TestAuthHandler"/>: send the user id in the X-Test-User header.
/// Emails go to <see cref="Emails"/> instead of a mail server.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    /// <summary>Every email the app "sent" (no mail server is used).</summary>
    public TestEmailSender Emails { get; } = new();

    /// <summary>Every log line the app wrote, from every category and level.</summary>
    public ListLoggerProvider Logs { get; } = new();

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine")
        .Build();

    public async Task InitializeAsync()
    {
        await _db.StartAsync();

        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _db.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _db.GetConnectionString());
        // The nightly rate job would call the real rate API; RateJobTests start it themselves.
        builder.UseSetting("RateJob:Enabled", "false");
        // POST /auth/login issues real tokens (the API itself uses TestAuthHandler instead).
        builder.UseSetting("Jwt:Key", "test-only-signing-key-0123456789abcdef");

        builder.ConfigureLogging(logging => logging.AddProvider(Logs).AddFilter<ListLoggerProvider>(null, LogLevel.Trace));

        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(TestAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
            services.AddSingleton<IEmailSender>(Emails);
        });
    }

    public async Task<int> CreateUserAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = new User { Email = $"{Guid.NewGuid():N}@test.local" };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    /// <summary>Runs a query against the test database, e.g. to check what was saved.</summary>
    public async Task<T> QueryDbAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        using var scope = Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public HttpClient ClientFor(string? userId)
    {
        var client = CreateClient();
        if (userId is not null)
            client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, userId);
        return client;
    }
}

/// <summary>All test classes marked [Collection(ApiCollection.Name)] share one ApiFactory (one database).</summary>
[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
