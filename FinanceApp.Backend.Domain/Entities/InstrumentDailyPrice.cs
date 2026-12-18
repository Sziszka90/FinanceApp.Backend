using FinanceApp.Backend.Domain.Common;

namespace FinanceApp.Backend.Domain.Entities;

public sealed class InstrumentDailyPrice : BaseEntity
{
  public Guid InstrumentId { get; private set; }
  public DateOnly TradingDate { get; private set; }
  public decimal Open { get; private set; }
  public decimal High { get; private set; }
  public decimal Low { get; private set; }
  public decimal Close { get; private set; }
  public long Volume { get; private set; }
  public bool IsSplitAdjusted { get; private set; }
  public string DataSource { get; private set; } = string.Empty;
  public DateTimeOffset RetrievedAt { get; private set; }

  private InstrumentDailyPrice() { }

  public InstrumentDailyPrice(Guid instrumentId, DateOnly tradingDate, decimal open,
    decimal high, decimal low, decimal close, long volume, bool isSplitAdjusted, string dataSource)
  {
    InstrumentId = instrumentId;
    TradingDate = tradingDate;
    IsSplitAdjusted = isSplitAdjusted;
    UpdateQuote(open, high, low, close, volume, dataSource);
  }

  public void UpdateQuote(decimal open, decimal high, decimal low, decimal close, long volume, string dataSource)
  {
    Open = open;
    High = high;
    Low = low;
    Close = close;
    Volume = volume;
    DataSource = dataSource;
    RetrievedAt = DateTimeOffset.UtcNow;
  }
}
