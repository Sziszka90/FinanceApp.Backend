namespace FinanceApp.Backend.Domain.Options;

public sealed class InvestmentMarketDataSettings
{
  public string ProviderMode { get; set; } = "SyntheticDemo";
  public string MassiveBaseUrl { get; set; } = "https://api.massive.com";
  public string MassiveApiKey { get; set; } = string.Empty;
  public int DailyRefreshHourUtc { get; set; } = 8;
  public bool CacheProviderResponses { get; set; } = true;
}
