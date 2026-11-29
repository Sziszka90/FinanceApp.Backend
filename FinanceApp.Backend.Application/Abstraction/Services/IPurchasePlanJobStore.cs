using FinanceApp.Backend.Application.Dtos.AIAnalytics;
using FinanceApp.Backend.Application.Dtos.RabbitMQDtos;

namespace FinanceApp.Backend.Application.Abstraction.Services;

public interface IPurchasePlanJobStore
{
  Task CreateAsync(string ownerEmail, Guid correlationId, PurchasePlanRequestDto request,
    string userAccessToken, CancellationToken cancellationToken = default);

  Task<PurchasePlanJobDto?> GetAsync(string ownerEmail, Guid correlationId,
    CancellationToken cancellationToken = default);

  Task SetStatusAsync(string ownerEmail, Guid correlationId, string status,
    string? result = null, string? error = null, bool clearSensitiveData = false,
    CancellationToken cancellationToken = default);
}
