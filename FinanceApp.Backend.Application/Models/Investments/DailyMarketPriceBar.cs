namespace FinanceApp.Backend.Application.Models.Investments;

public sealed record DailyMarketPriceBar(string Symbol, DateOnly TradingDate, decimal Open, decimal High,
  decimal Low, decimal Close, long Volume, bool IsSplitAdjusted);
