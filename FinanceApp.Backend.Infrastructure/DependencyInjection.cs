using FinanceApp.Backend.Application.Abstraction.Clients;
using FinanceApp.Backend.Application.Abstraction.Services;
using FinanceApp.Backend.Application.Clients;
using FinanceApp.Backend.Domain.Options;
using FinanceApp.Backend.Infrastructure.Cache;
using FinanceApp.Backend.Infrastructure.Clients;
using FinanceApp.Backend.Infrastructure.EntityFramework;
using FinanceApp.Backend.Infrastructure.EntityFramework.Common;
using FinanceApp.Backend.Infrastructure.RabbitMq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FinanceApp.Backend.Infrastructure;

public static class DependencyInjection
{
  public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
  {
    services.AddEntityFrameworkCore(configuration);
    services.AddEntityFrameworkCorePersistence();
    services.AddRabbitMq();
    services.AddCache(configuration);
    services.AddHttpClient<MassiveInvestmentMarketDataProvider>();
    services.AddScoped<IInvestmentMarketDataProvider>(provider =>
      string.Equals(provider.GetRequiredService<IOptions<InvestmentMarketDataSettings>>().Value.ProviderMode,
        "MassivePersonal", StringComparison.OrdinalIgnoreCase)
        ? provider.GetRequiredService<MassiveInvestmentMarketDataProvider>()
        : provider.GetRequiredService<SyntheticInvestmentMarketDataProvider>());
    services.AddScoped<SyntheticInvestmentMarketDataProvider>();

    return services;
  }

  public static IServiceCollection AddInfrastructureTesting(this IServiceCollection services)
  {
    services.AddEntityFrameworkCorePersistence();
    services.AddDistributedMemoryCache();
    services.AddSingleton<IRabbitMqClient, TestingRabbitMqClient>();
    services.AddSingleton<IPdfImportStatusStore, PdfImportStatusStore>();
    services.AddSingleton<IPurchasePlanJobStore, PurchasePlanJobStore>();
    services.AddSingleton<IInvestmentMarketDataRateLimiter, NoOpInvestmentMarketDataRateLimiter>();
    services.AddScoped<IInvestmentMarketDataProvider, SyntheticInvestmentMarketDataProvider>();

    return services;
  }
}
