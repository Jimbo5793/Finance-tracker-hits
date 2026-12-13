using FinancialApp.BLL.Services;
using FinancialApp.DAL;
using FinancialApp.DB.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.AspNetCore.Identity;

namespace FinancialApp.BLL;

public static class BllServiceExtensions
{
    public static IServiceCollection AddBusiness(this IServiceCollection services)
    {
        services.AddDataAccess();
        services.AddScoped<ICurrencyService, CurrencyService>();
        services.AddScoped<IWalletService, WalletService>();
        services.AddScoped<IOperationService, OperationService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IWalletBalanceCalculator, WalletBalanceCalculator>();
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ICurrencyConverter, CurrencyConverter>();
        services.AddScoped<IExchangeRateService, ExchangeRateService>();
        services.AddHttpClient<IRateProvider, ExchangeRateApiProvider>()
            .RedactLoggedHeaders(["Authorization"]);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IMonthRule, MonthRule>();
        services.AddScoped<IRateJob, RateJob>();
        services.AddScoped<IEmailSender, SmtpEmailSender>();
        services.AddScoped<ISignupService, SignupService>();
        services.AddScoped<IUserSettingsService, UserSettingsService>();
        services.AddScoped<IStatisticsService, StatisticsService>();
        services.AddScoped<IPlanService, PlanService>();
        services.AddScoped<IPasswordResetService, PasswordResetService>();
        services.AddScoped<IRecurringOperationService, RecurringOperationService>();
        services.AddScoped<IRecurringJob, RecurringJob>();
        return services;
    }
}