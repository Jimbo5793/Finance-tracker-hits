using FinancialApp.API.Auth;
using FinancialApp.API.Jobs;
using FinancialApp.BLL;
using FinancialApp.BLL.Models;
using FinancialApp.DB;
using FinancialApp.DB.Entities;
using FinancialApp.BLL.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Microsoft.AspNetCore.Identity;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(c =>
{
    c.MapType<System.Text.Json.JsonElement>(() => new OpenApiSchema
    {
        Type = JsonSchemaType.Number,
        Format = "decimal"
    });
    
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Token"
    });

    c.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

var authDisabled = builder.Configuration.GetValue<bool>("Auth:Disabled");

if (authDisabled)
{
    builder.Services
        .AddAuthentication(DevAuthHandler.SchemeName)
        .AddScheme<AuthenticationSchemeOptions, DevAuthHandler>(DevAuthHandler.SchemeName, null);
}

else
{
    builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer();
    builder.Services.ConfigureOptions<ConfigureJwtBearer>();
}

builder.Services.AddAuthorization();
builder.Services.AddBusiness();
builder.Services.Configure<RateProviderOptions>(builder.Configuration.GetSection(RateProviderOptions.Section));
builder.Services.Configure<RateJobOptions>(builder.Configuration.GetSection(RateJobOptions.Section));
builder.Services.AddHostedService<NightlyRateJobService>();
builder.Services.Configure<RecurringJobOptions>(builder.Configuration.GetSection(RecurringJobOptions.Section));
builder.Services.AddHostedService<RecurringJobService>();
builder.Services.Configure<SessionTimeoutOptions>(builder.Configuration.GetSection(SessionTimeoutOptions.Section));
builder.Services.Configure<AppTimeOptions>(builder.Configuration.GetSection(AppTimeOptions.Section));
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection(SmtpOptions.Section));
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.Section));
builder.Services.AddSingleton<ITokenIssuer, JwtTokenIssuer>();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy => policy
        .WithOrigins("http://localhost:3000")
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var app = builder.Build();


if (authDisabled)
    app.Logger.LogWarning("AUTH IS DISABLED (Auth:Disabled=true). Every request runs as the dev user. Never use this in production.");

if (builder.Configuration.GetValue<bool>("Database:AutoMigrate"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();

    if (authDisabled && !await db.Users.AnyAsync(u => u.Email == "dev@local.test"))
    {
        db.Users.Add(new User { Email = "dev@local.test" });
        await db.SaveChangesAsync();
    }
    
    var seedPassword = builder.Configuration["Seed:Password"];
    if (!string.IsNullOrEmpty(seedPassword))
        await UserSeeder.SeedAsync(db, scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>(), seedPassword);
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program { }
