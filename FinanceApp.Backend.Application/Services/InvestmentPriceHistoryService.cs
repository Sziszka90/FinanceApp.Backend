using FinanceApp.Backend.Application.Abstraction.Clients;
using FinanceApp.Backend.Application.Abstraction.Repositories;
using FinanceApp.Backend.Domain.Entities;

namespace FinanceApp.Backend.Application.Services;

public sealed class InvestmentPriceHistoryService(
  IInvestmentMarketDataProvider provider,
  IRepository<InstrumentDailyPrice> prices,
  IInvestmentPriceRepository writer)
{
  public const int HISTORY_DAYS = 365;

  public static DateOnly LastCompletedDate => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));

  public async Task<List<InstrumentDailyPrice>> ReadAsync(Guid instrumentId, DateOnly from, DateOnly to,
    CancellationToken token)
  {
    var source = provider.Name;
    var saved = await prices.GetAllAsync(price => price.InstrumentId == instrumentId && price.DataSource == source &&
      price.IsSplitAdjusted && price.TradingDate >= from && price.TradingDate <= to, true, token);
    return saved.OrderBy(price => price.TradingDate).ToList();
  }

  public async Task<List<InstrumentDailyPrice>> GetOrBackfillAsync(InvestmentInstrument instrument, DateOnly from,
    DateOnly to, CancellationToken token)
  {
    var saved = await ReadAsync(instrument.Id, from, to, token);
    if (saved.Count > 0)
    {
      return saved;
    }

    await FetchAndSaveAsync(instrument, to.AddDays(-HISTORY_DAYS), to, token);
    return await ReadAsync(instrument.Id, from, to, token);
  }

  public async Task FetchAndSaveAsync(InvestmentInstrument instrument, DateOnly from, DateOnly to,
    CancellationToken token)
  {
    var bars = await provider.GetHistoricalPricesAsync(instrument.Symbol, from, to, token);
    var completed = bars.Where(bar => bar.IsSplitAdjusted && bar.TradingDate >= from && bar.TradingDate <= to &&
      bar.Close > 0 && string.Equals(bar.Symbol, instrument.Symbol, StringComparison.OrdinalIgnoreCase))
      .DistinctBy(bar => bar.TradingDate).ToArray();
    await writer.SaveAsync(instrument.Id, provider.Name, completed, token);
  }
}
