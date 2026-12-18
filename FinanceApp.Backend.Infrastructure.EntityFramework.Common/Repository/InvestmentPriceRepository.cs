using System.Data;
using FinanceApp.Backend.Application.Abstraction.Repositories;
using FinanceApp.Backend.Application.Models.Investments;
using FinanceApp.Backend.Domain.Entities;
using FinanceApp.Backend.Infrastructure.EntityFramework.Context;
using Microsoft.EntityFrameworkCore;

namespace FinanceApp.Backend.Infrastructure.EntityFramework.Common.Repository;

public sealed class InvestmentPriceRepository(FinanceAppDbContext db) : IInvestmentPriceRepository
{
  public async Task SaveAsync(Guid instrumentId, string source, IReadOnlyList<DailyMarketPriceBar> bars,
    CancellationToken token)
  {
    if (bars.Count == 0)
    {
      return;
    }

    var dates = bars.Select(bar => bar.TradingDate).ToArray();
    await db.Database.CreateExecutionStrategy().ExecuteAsync(async cancellationToken =>
    {
      // Requests and the daily worker can save the same session concurrently.
      await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
      var existing = await db.InstrumentDailyPrice.Where(price => price.InstrumentId == instrumentId &&
        price.IsSplitAdjusted && dates.Contains(price.TradingDate)).ToDictionaryAsync(price => price.TradingDate, cancellationToken);
      var changed = new List<InstrumentDailyPrice>();
      try
      {
        foreach (var bar in bars)
        {
          if (existing.TryGetValue(bar.TradingDate, out var saved))
          {
            if (saved.DataSource != source)
            {
              saved.UpdateQuote(bar.Open, bar.High, bar.Low, bar.Close, bar.Volume, source);
              changed.Add(saved);
            }
          }
          else
          {
            var price = new InstrumentDailyPrice(instrumentId, bar.TradingDate, bar.Open, bar.High, bar.Low,
              bar.Close, bar.Volume, true, source);
            db.InstrumentDailyPrice.Add(price);
            changed.Add(price);
          }
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
      }
      finally
      {
        // A retry must load current rows instead of reusing the failed attempt's tracked entities.
        foreach (var price in changed)
        {
          db.Entry(price).State = EntityState.Detached;
        }
      }
    }, token);
  }
}
