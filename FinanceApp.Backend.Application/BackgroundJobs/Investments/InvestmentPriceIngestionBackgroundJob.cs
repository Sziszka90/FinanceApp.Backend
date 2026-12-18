using FinanceApp.Backend.Application.Abstraction.Clients;
using FinanceApp.Backend.Application.Abstraction.Repositories;
using FinanceApp.Backend.Application.Services;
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
      var delay = TimeSpan.FromMinutes(30);
      try
      {
        if (await IngestLatestSessionAsync(stoppingToken))
        {
          delay = TimeUntilNextRefresh();
        }
        else
        {
          _logger.LogInformation("No completed market session data yet; checking again in 30 minutes");
        }
      }
      catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
      catch (Exception error)
      {
        _logger.LogWarning(error, "Investment daily market-data refresh failed; retrying in 30 minutes");
      }

      await Task.Delay(delay, stoppingToken);
    }
  }

  private async Task<bool> IngestLatestSessionAsync(CancellationToken cancellationToken)
  {
    using var scope = _scopeFactory.CreateScope();
    var provider = scope.ServiceProvider.GetRequiredService<IInvestmentMarketDataProvider>();
    var instruments = scope.ServiceProvider.GetRequiredService<IRepository<InvestmentInstrument>>();
    var watchlist = scope.ServiceProvider.GetRequiredService<IRepository<InvestmentWatchlistItem>>();
    var history = scope.ServiceProvider.GetRequiredService<InvestmentPriceHistoryService>();
    var writer = scope.ServiceProvider.GetRequiredService<IInvestmentPriceRepository>();
    var watched = await watchlist.GetAllAsync(noTracking: true, cancellationToken: cancellationToken);
    var selectedIds = watched.Select(item => item.InstrumentId).ToHashSet();
    if (selectedIds.Count == 0)
    {
      return true;
    }

    var tracked = await instruments.GetAllAsync(item => item.Symbol == "SPY" || item.Symbol == "XLK" ||
      selectedIds.Contains(item.Id), true, cancellationToken);
    var yesterday = InvestmentPriceHistoryService.LastCompletedDate;
    for (var offset = 0; offset < 7; offset++)
    {
      var tradingDate = yesterday.AddDays(-offset);
      if (tradingDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
      {
        continue;
      }

      var grouped = await provider.GetGroupedDailyPricesAsync(tradingDate, cancellationToken);
      var bySymbol = grouped.Where(bar => bar.TradingDate == tradingDate && bar.IsSplitAdjusted && bar.Close > 0)
        .DistinctBy(bar => bar.Symbol, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(bar => bar.Symbol, StringComparer.OrdinalIgnoreCase);
      if (!bySymbol.ContainsKey("SPY"))
      {
        continue;
      }

      var previousWeekday = tradingDate.DayOfWeek == DayOfWeek.Monday ? tradingDate.AddDays(-3) : tradingDate.AddDays(-1);
      var firstDate = tradingDate.AddDays(-InvestmentPriceHistoryService.HISTORY_DAYS);
      var succeeded = true;
      foreach (var instrument in tracked)
      {
        try
        {
          var saved = await history.ReadAsync(instrument.Id, firstDate, tradingDate, cancellationToken);
          var latest = saved.LastOrDefault()?.TradingDate;
          if (latest == tradingDate)
          {
            continue;
          }

          if (latest == previousWeekday && bySymbol.TryGetValue(instrument.Symbol, out var bar))
          {
            await writer.SaveAsync(instrument.Id, provider.Name, [bar], cancellationToken);
          }
          else
          {
            var from = latest?.AddDays(1) ?? firstDate;
            await history.FetchAndSaveAsync(instrument, from, tradingDate, cancellationToken);
          }
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
          succeeded = false;
          _logger.LogWarning(error, "Could not refresh closing prices for {Symbol}", instrument.Symbol);
        }
      }

      return succeeded;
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
