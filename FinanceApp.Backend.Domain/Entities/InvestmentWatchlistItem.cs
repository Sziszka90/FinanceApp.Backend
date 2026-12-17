using FinanceApp.Backend.Domain.Common;

namespace FinanceApp.Backend.Domain.Entities;

public sealed class InvestmentWatchlistItem : BaseEntity
{
  public Guid UserId { get; private set; }
  public Guid InstrumentId { get; private set; }
  public InvestmentInstrument Instrument { get; private set; } = null!;

  private InvestmentWatchlistItem() { }

  public InvestmentWatchlistItem(Guid userId, Guid instrumentId)
  {
    UserId = userId;
    InstrumentId = instrumentId;
  }
}
