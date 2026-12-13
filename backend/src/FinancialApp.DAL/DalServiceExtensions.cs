using FinancialApp.DAL.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace FinancialApp.DAL;

public static class DalServiceExtensions
{
    public static IServiceCollection AddDataAccess(this IServiceCollection services)
    {
        services.AddScoped<ICurrencyRepository, CurrencyRepository>();
        services.AddScoped<IWalletRepository, WalletRepository>();
        services.AddScoped<IOperationRepository, OperationRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IAuthTokenRepository, AuthTokenRepository>();
        services.AddScoped<IExchangeRateRepository, ExchangeRateRepository>();
        services.AddScoped<IRateJobRunRepository, RateJobRunRepository>();
        services.AddScoped<IPendingSignupRepository, PendingSignupRepository>();
        services.AddScoped<IPlanRepository, PlanRepository>();
        services.AddScoped<IPasswordResetCodeRepository, PasswordResetCodeRepository>();
        services.AddScoped<IRecurringOperationRepository, RecurringOperationRepository>();
        services.AddScoped<IRecurringRunIssueRepository, RecurringRunIssueRepository>();
        return services;
    }
}