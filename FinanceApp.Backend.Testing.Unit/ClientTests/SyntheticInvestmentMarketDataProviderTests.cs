using FinanceApp.Backend.Application.Clients;

namespace FinanceApp.Backend.Testing.Unit.ClientTests;

public sealed class SyntheticInvestmentMarketDataProviderTests
{
  [Fact]
  public async Task History_IsReproducibleAndContainsWeekdaysOnly()
  {
    var provider = new SyntheticInvestmentMarketDataProvider();
    var from = new DateOnly(2026, 1, 1);
    var to = new DateOnly(2026, 1, 30);

    var first = await provider.GetHistoricalPricesAsync("AAPL", from, to, CancellationToken.None);
    var repeat = await provider.GetHistoricalPricesAsync("AAPL", from, to, CancellationToken.None);

    Assert.Equal(first, repeat);
    Assert.NotEmpty(first);
    Assert.All(first, bar => Assert.Contains(bar.TradingDate.DayOfWeek, new[] { DayOfWeek.Monday, DayOfWeek.Tuesday,
      DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday }));
  }

  [Theory]
  [InlineData("2026-01-19")]
  [InlineData("2026-04-03")]
  [InlineData("2026-11-26")]
  [InlineData("2026-12-25")]
  public async Task History_ExcludesUsMarketHolidays(string holiday)
  {
    var date = DateOnly.Parse(holiday);
    var bars = await new SyntheticInvestmentMarketDataProvider().GetHistoricalPricesAsync(
      "SPY", date, date, CancellationToken.None);
    Assert.Empty(bars);
  }
}
