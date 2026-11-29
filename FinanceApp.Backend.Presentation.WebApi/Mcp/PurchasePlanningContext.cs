namespace FinanceApp.Backend.Presentation.WebApi.Mcp;

public sealed record PurchasePlanningTransaction(
  DateTimeOffset Date, string Type, decimal Amount, string Group);

public sealed record PurchasePlanningContext(
  string Currency,
  decimal Balance,
  DateTimeOffset BalanceAsOf,
  DateOnly? OpeningBalanceAsOf,
  DateOnly HistoryFrom,
  int HistoryMonths,
  decimal ConvertedPrice,
  DateTimeOffset RateAsOf,
  IReadOnlyList<PurchasePlanningTransaction> Transactions);
