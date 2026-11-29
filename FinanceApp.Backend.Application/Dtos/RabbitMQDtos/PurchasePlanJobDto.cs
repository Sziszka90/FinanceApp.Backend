using FinanceApp.Backend.Application.Dtos.AIAnalytics;

namespace FinanceApp.Backend.Application.Dtos.RabbitMQDtos;

public sealed record PurchasePlanJobDto(
  Guid CorrelationId,
  string OwnerEmail,
  string Status,
  DateTimeOffset UpdatedAt,
  PurchasePlanRequestDto? Request,
  string? UserAccessToken,
  string? Result,
  string? Error);
