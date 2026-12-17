using FinanceApp.Backend.Application.Models.Investments;

namespace FinanceApp.Backend.Application.Abstraction.Clients;

public interface IInvestmentMarketDataProvider
{
  string Name { get; }
  Task<IReadOnlyList<MarketInstrumentSearchResult>> SearchInstrumentsAsync(string query, CancellationToken cancellationToken);
  Task<IReadOnlyList<DailyMarketPriceBar>> GetHistoricalPricesAsync(string symbol, DateOnly from, DateOnly to, CancellationToken cancellationToken);
  Task<IReadOnlyList<DailyMarketPriceBar>> GetGroupedDailyPricesAsync(DateOnly tradingDate, CancellationToken cancellationToken);
}

public interface IInvestmentMarketDataRateLimiter
{
  Task WaitForSlotAsync(CancellationToken cancellationToken);
}
