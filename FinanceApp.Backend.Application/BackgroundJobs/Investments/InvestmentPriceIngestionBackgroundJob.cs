using FinanceApp.Backend.Application.Abstraction.Clients;
using FinanceApp.Backend.Application.Abstraction.Repositories;
using FinanceApp.Backend.Domain.Entities;
using FinanceApp.Backend.Domain.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FinanceApp.Backend.Application.BackgroundJobs.Investments;

public sealed class InvestmentPriceIngestionBackgroundJob : BackgroundService
{
  private readonly IServiceScopeFactory _scopeFactory;
  private readonly InvestmentMarketDataSettings _settings;
  private readonly ILogger<InvestmentPriceIngestionBackgroundJob> _logger;

  public InvestmentPriceIngestionBackgroundJob(IServiceScopeFactory scopeFactory,
    IOptions<InvestmentMarketDataSettings> settings, ILogger<InvestmentPriceIngestionBackgroundJob> logger)
  { _scopeFactory = scopeFactory; _settings = settings.Value; _logger = logger; }

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    using (var scope = _scopeFactory.CreateScope())
    {
      var provider = scope.ServiceProvider.GetRequiredService<IInvestmentMarketDataProvider>();
      if (!string.Equals(provider.Name, "Massive", StringComparison.OrdinalIgnoreCase))
      {
        return;
      }
    }
    while (!stoppingToken.IsCancellationRequested)
    {
      await Task.Delay(TimeUntilNextRefresh(), stoppingToken);
      while (!stoppingToken.IsCancellationRequested)
      {
        try
        {
          if (await IngestLatestSessionAsync(stoppingToken))
          {
            break;
          }

          _logger.LogInformation("No completed market session data yet; checking again in 30 minutes");
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        catch (Exception error)
        {
          _logger.LogWarning(error, "Investment daily market-data refresh failed; retrying in 30 minutes");
        }
        await Task.Delay(TimeSpan.FromMinutes(30), stoppingToken);
      }
    }
  }

  private async Task<bool> IngestLatestSessionAsync(CancellationToken cancellationToken)
  {
    using var scope = _scopeFactory.CreateScope();
    var provider = scope.ServiceProvider.GetRequiredService<IInvestmentMarketDataProvider>();
    var instruments = scope.ServiceProvider.GetRequiredService<IRepository<InvestmentInstrument>>();
    var watchlist = scope.ServiceProvider.GetRequiredService<IRepository<InvestmentWatchlistItem>>();
    var prices = scope.ServiceProvider.GetRequiredService<IRepository<InstrumentDailyPrice>>();
    var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
    var watched = await watchlist.GetAllAsync(noTracking: true, cancellationToken: cancellationToken);
    var selectedIds = watched.Select(item => item.InstrumentId).ToHashSet();
    var tracked = await instruments.GetAllAsync(item => item.Symbol == "SPY" || item.Symbol == "QQQ" || item.Symbol == "XLK" || selectedIds.Contains(item.Id), true, cancellationToken);
    var yesterday = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
    for (var offset = 0; offset < 7; offset++)
    {
      var tradingDate = yesterday.AddDays(-offset);
      if (tradingDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
      {
        continue;
      }

      var grouped = await provider.GetGroupedDailyPricesAsync(tradingDate, cancellationToken);
      var bySymbol = grouped.Where(bar => bar.TradingDate == tradingDate && bar.IsSplitAdjusted)
        .ToDictionary(bar => bar.Symbol, StringComparer.OrdinalIgnoreCase);
      var created = 0;
      var foundTrackedBars = false;
      foreach (var instrument in tracked)
      {
        if (!bySymbol.TryGetValue(instrument.Symbol, out var bar))
        {
          continue;
        }

        foundTrackedBars = true;
        var existing = await prices.GetSingleOrDefaultAsync(item => item.InstrumentId == instrument.Id &&
          item.TradingDate == tradingDate && item.IsSplitAdjusted, true, cancellationToken);
        if (existing is not null)
        {
          continue;
        }

        await prices.CreateAsync(new InstrumentDailyPrice(instrument.Id, tradingDate, bar.Open, bar.High, bar.Low,
          bar.Close, bar.Volume, true, provider.Name), cancellationToken);
        created++;
      }
      if (created > 0)
      {
        await unitOfWork.SaveChangesAsync(cancellationToken);
      }

      if (foundTrackedBars)
      {
        return true;
      }
    }
    return false;
  }

  private TimeSpan TimeUntilNextRefresh()
  {
    var now = DateTimeOffset.UtcNow;
    var next = new DateTimeOffset(now.Year, now.Month, now.Day, _settings.DailyRefreshHourUtc, 0, 0, TimeSpan.Zero);
    if (next <= now)
    {
      next = next.AddDays(1);
    }

    return next - now;
  }
}
