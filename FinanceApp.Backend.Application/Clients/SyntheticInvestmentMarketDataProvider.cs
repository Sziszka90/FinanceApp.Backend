using FinanceApp.Backend.Application.Abstraction.Clients;
using FinanceApp.Backend.Application.Models.Investments;

namespace FinanceApp.Backend.Application.Clients;

public sealed class SyntheticInvestmentMarketDataProvider : IInvestmentMarketDataProvider
{
  private static readonly Dictionary<string, decimal> _basePrices = new(StringComparer.OrdinalIgnoreCase)
  {
    ["AAPL"] = 210m,
    ["MSFT"] = 420m,
    ["NVDA"] = 140m,
    ["AMZN"] = 220m,
    ["GOOGL"] = 190m,
    ["META"] = 600m,
    ["TSLA"] = 340m,
    ["SPY"] = 600m,
    ["QQQ"] = 520m,
    ["XLK"] = 230m
  };

  public string Name => "SyntheticDemo";

  public Task<IReadOnlyList<MarketInstrumentSearchResult>> SearchInstrumentsAsync(string query,
    CancellationToken cancellationToken)
  {
    cancellationToken.ThrowIfCancellationRequested();
    var needle = query.Trim();
    var results = _basePrices.Keys
      .Where(symbol => symbol.Contains(needle, StringComparison.OrdinalIgnoreCase))
      .Select(symbol => new MarketInstrumentSearchResult(symbol, symbol, "NASDAQ/NYSE", "USD", null))
      .ToArray();
    return Task.FromResult<IReadOnlyList<MarketInstrumentSearchResult>>(results);
  }

  public Task<IReadOnlyList<DailyMarketPriceBar>> GetHistoricalPricesAsync(string symbol, DateOnly from, DateOnly to,
    CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<DailyMarketPriceBar>>(Generate(symbol, from, to));

  public Task<IReadOnlyList<DailyMarketPriceBar>> GetGroupedDailyPricesAsync(DateOnly tradingDate,
    CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<DailyMarketPriceBar>>(_basePrices.Keys
      .SelectMany(symbol => Generate(symbol, tradingDate.AddDays(-1), tradingDate)).Where(bar => bar.TradingDate == tradingDate).ToArray());

  private static IReadOnlyList<DailyMarketPriceBar> Generate(string symbol, DateOnly from, DateOnly to)
  {
    if (!_basePrices.TryGetValue(symbol, out var baseline))
    {
      return [];
    }

    var seed = symbol.Aggregate(17, (value, character) => (value * 31 + character) % 997);
    var result = new List<DailyMarketPriceBar>();
    var date = from;
    var session = 0;
    while (date <= to)
    {
      if (date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !IsUsMarketHoliday(date))
      {
        var close = baseline * (1m + (decimal)Math.Sin((session + seed) * 0.035) * 0.035m)
          * (1m + (decimal)session * 0.00015m);
        var open = close * (1m + (decimal)Math.Sin((session + seed) * 0.73) * 0.004m);
        result.Add(new DailyMarketPriceBar(symbol, date, open, Math.Max(open, close) * 1.006m,
          Math.Min(open, close) * 0.994m, close, 1000000 + session * 75, true));
        session++;
      }
      date = date.AddDays(1);
    }
    return result;
  }

  private static bool IsUsMarketHoliday(DateOnly date)
  {
    var year = date.Year;
    var holidays = new HashSet<DateOnly>
    {
      Observed(new DateOnly(year, 1, 1)), NthWeekday(year, 1, DayOfWeek.Monday, 3),
      NthWeekday(year, 2, DayOfWeek.Monday, 3), LastWeekday(year, 5, DayOfWeek.Monday),
      Observed(new DateOnly(year, 6, 19)), Observed(new DateOnly(year, 7, 4)),
      NthWeekday(year, 9, DayOfWeek.Monday, 1), NthWeekday(year, 11, DayOfWeek.Thursday, 4),
      Observed(new DateOnly(year, 12, 25))
    };
    return holidays.Contains(date) || GoodFriday(year) == date;
  }

  private static DateOnly Observed(DateOnly holiday) => holiday.DayOfWeek switch
  {
    DayOfWeek.Saturday => holiday.AddDays(-1),
    DayOfWeek.Sunday => holiday.AddDays(1),
    _ => holiday
  };

  private static DateOnly NthWeekday(int year, int month, DayOfWeek weekday, int occurrence)
  {
    var first = new DateOnly(year, month, 1);
    return first.AddDays(((int)weekday - (int)first.DayOfWeek + 7) % 7 + (occurrence - 1) * 7);
  }

  private static DateOnly LastWeekday(int year, int month, DayOfWeek weekday)
  {
    var last = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
    return last.AddDays(-(((int)last.DayOfWeek - (int)weekday + 7) % 7));
  }

  private static DateOnly GoodFriday(int year)
  {
    var a = year % 19; var b = year / 100; var c = year % 100; var d = b / 4; var e = b % 4;
    var f = (b + 8) / 25; var g = (b - f + 1) / 3; var h = (19 * a + b - d - g + 15) % 30;
    var i = c / 4; var k = c % 4; var l = (32 + 2 * e + 2 * i - h - k) % 7;
    var m = (a + 11 * h + 22 * l) / 451; var month = (h + l - 7 * m + 114) / 31;
    var day = (h + l - 7 * m + 114) % 31 + 1;
    return new DateOnly(year, month, day).AddDays(-2);
  }
}
