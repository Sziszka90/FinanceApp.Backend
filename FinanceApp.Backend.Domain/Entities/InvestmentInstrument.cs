using FinanceApp.Backend.Domain.Common;

namespace FinanceApp.Backend.Domain.Entities;

public sealed class InvestmentInstrument : BaseEntity
{
  public string Symbol { get; private set; } = string.Empty;
  public string CompanyName { get; private set; } = string.Empty;
  public string Exchange { get; private set; } = string.Empty;
  public string? Sector { get; private set; }
  public string Currency { get; private set; } = "USD";
  public string? Cik { get; private set; }
  public bool IsActive { get; private set; } = true;

  private InvestmentInstrument() { }

  public InvestmentInstrument(string symbol, string companyName, string exchange = "",
    string? sector = null, string currency = "USD", string? cik = null)
  {
    Symbol = NormalizeSymbol(symbol);
    CompanyName = companyName.Trim();
    Exchange = exchange.Trim();
    Sector = string.IsNullOrWhiteSpace(sector) ? null : sector.Trim();
    Currency = currency.Trim().ToUpperInvariant();
    Cik = string.IsNullOrWhiteSpace(cik) ? null : cik.Trim().PadLeft(10, '0');
  }

  public static string NormalizeSymbol(string symbol) => symbol.Trim().ToUpperInvariant();
}
