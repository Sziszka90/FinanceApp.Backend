using FinanceApp.Backend.Application.Models.Investments;

namespace FinanceApp.Backend.Application.Abstraction.Repositories;

public interface IInvestmentPriceRepository
{
  Task SaveAsync(Guid instrumentId, string source, IReadOnlyList<DailyMarketPriceBar> bars, CancellationToken token);
}
