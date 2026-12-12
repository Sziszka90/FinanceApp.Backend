namespace FinanceApp.Backend.Application.Dtos.AIAnalytics;

public sealed record PurchasePlanRequestDto(
  string Item, decimal Price, string Currency, DateOnly PurchaseDate, decimal MinimumBalance = 0m);
