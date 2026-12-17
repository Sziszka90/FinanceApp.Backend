using FinanceApp.Backend.Application.Abstraction.Clients;

namespace FinanceApp.Backend.Application.Clients;

public sealed class NoOpInvestmentMarketDataRateLimiter : IInvestmentMarketDataRateLimiter
{
  public Task WaitForSlotAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
