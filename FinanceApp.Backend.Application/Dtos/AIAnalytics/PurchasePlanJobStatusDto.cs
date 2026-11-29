namespace FinanceApp.Backend.Application.Dtos.AIAnalytics;

public sealed record PurchasePlanJobStatusDto(
  Guid CorrelationId,
  string Status,
  string? Result,
  string? Error,
  DateTimeOffset UpdatedAt);
