namespace FinanceApp.Backend.Application.Dtos.AIAnalytics;

public sealed record SavedPurchasePlanDto(Guid Id, Guid SourceCorrelationId, string Result, DateTimeOffset SavedAt);
