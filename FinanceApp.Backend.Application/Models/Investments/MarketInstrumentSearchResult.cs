namespace FinanceApp.Backend.Application.Models.Investments;

public sealed record MarketInstrumentSearchResult(string Symbol, string CompanyName, string Exchange,
  string Currency, string? Cik);
