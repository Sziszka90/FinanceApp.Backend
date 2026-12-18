using FinanceApp.Backend.Domain.Entities;
using FinanceApp.Backend.Domain.Options;

namespace FinanceApp.Backend.Testing.Unit.DomainTests;

public sealed class InvestmentAndCategorizationEntityTests
{
  [Fact]
  public void CategorizationRule_UpdateChangesMerchantAndGroup()
  {
    var rule = new CategorizationRule
    {
      UserId = Guid.NewGuid(),
      MerchantText = "old merchant",
      TransactionGroupId = Guid.NewGuid()
    };
    var groupId = Guid.NewGuid();

    rule.Update("  New Merchant  ", groupId);

    Assert.Equal("  New Merchant  ", rule.MerchantText);
    Assert.Equal(groupId, rule.TransactionGroupId);
    Assert.NotEqual(Guid.Empty, rule.UserId);
  }

  [Fact]
  public void InvestmentInstrument_NormalizesAndExposesInstrumentData()
  {
    var instrument = new InvestmentInstrument("  aapl ", "  Apple Inc.  ", " NASDAQ ", " Technology ",
      "usd", "320193");

    Assert.Equal("AAPL", instrument.Symbol);
    Assert.Equal("AAPL", InvestmentInstrument.NormalizeSymbol(" aapl "));
    Assert.Equal("Apple Inc.", instrument.CompanyName);
    Assert.Equal("NASDAQ", instrument.Exchange);
    Assert.Equal("Technology", instrument.Sector);
    Assert.Equal("USD", instrument.Currency);
    Assert.Equal("0000320193", instrument.Cik);
    Assert.True(instrument.IsActive);
  }

  [Fact]
  public void InvestmentInstrument_EmptyOptionalFieldsBecomeNull()
  {
    var instrument = new InvestmentInstrument("spy", "SPDR S&P 500", sector: "  ", cik: "  ");

    Assert.Null(instrument.Sector);
    Assert.Null(instrument.Cik);
    Assert.Equal("USD", instrument.Currency);
  }

  [Fact]
  public void InstrumentDailyPrice_StoresMarketBarAndRetrievalTime()
  {
    var retrievedBefore = DateTimeOffset.UtcNow;
    var instrumentId = Guid.NewGuid();
    var tradingDate = new DateOnly(2026, 12, 17);

    var price = new InstrumentDailyPrice(instrumentId, tradingDate, 99m, 105m, 98m, 103m,
      2500, true, "SyntheticDemo");

    Assert.Equal(instrumentId, price.InstrumentId);
    Assert.Equal(tradingDate, price.TradingDate);
    Assert.Equal(99m, price.Open);
    Assert.Equal(105m, price.High);
    Assert.Equal(98m, price.Low);
    Assert.Equal(103m, price.Close);
    Assert.Equal(2500, price.Volume);
    Assert.True(price.IsSplitAdjusted);
    Assert.Equal("SyntheticDemo", price.DataSource);
    Assert.InRange(price.RetrievedAt, retrievedBefore, DateTimeOffset.UtcNow);
  }

  [Fact]
  public void InvestmentWatchlistItem_StoresUserAndInstrumentIds()
  {
    var userId = Guid.NewGuid();
    var instrumentId = Guid.NewGuid();

    var item = new InvestmentWatchlistItem(userId, instrumentId);

    Assert.Equal(userId, item.UserId);
    Assert.Equal(instrumentId, item.InstrumentId);
  }

  [Fact]
  public void CacheSettings_ExposeConnectionAndInstanceNames()
  {
    var defaults = new CacheSettings();
    var configured = new CacheSettings { ConnectionString = "redis:6379", InstanceName = "Finance:" };

    Assert.Equal(string.Empty, defaults.ConnectionString);
    Assert.Equal(string.Empty, defaults.InstanceName);
    Assert.Equal("redis:6379", configured.ConnectionString);
    Assert.Equal("Finance:", configured.InstanceName);
  }

  [Fact]
  public void AIAnalyticsSettings_ExposeEndpointAndToken()
  {
    var settings = new AIAnalyticsSettings { ApiUrl = "https://analytics.test", Token = "secret" };

    Assert.Equal("https://analytics.test", settings.ApiUrl);
    Assert.Equal("secret", settings.Token);
  }
}
