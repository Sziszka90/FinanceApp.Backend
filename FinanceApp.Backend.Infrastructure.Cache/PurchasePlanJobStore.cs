using System.Text.Json;
using FinanceApp.Backend.Application.Abstraction.Services;
using FinanceApp.Backend.Application.Dtos.AIAnalytics;
using FinanceApp.Backend.Application.Dtos.RabbitMQDtos;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace FinanceApp.Backend.Infrastructure.Cache;

public sealed class PurchasePlanJobStore(IDistributedCache cache, ILogger<PurchasePlanJobStore> logger)
  : IPurchasePlanJobStore
{
  private static readonly TimeSpan _retention = TimeSpan.FromHours(2);

  public Task CreateAsync(string ownerEmail, Guid correlationId, PurchasePlanRequestDto request,
    string userAccessToken, CancellationToken cancellationToken = default) =>
    SaveAsync(new PurchasePlanJobDto(correlationId, ownerEmail, "queued", DateTimeOffset.UtcNow,
      request, userAccessToken, null, null), cancellationToken);

  public async Task<PurchasePlanJobDto?> GetAsync(string ownerEmail, Guid correlationId,
    CancellationToken cancellationToken = default)
  {
    try
    {
      var json = await cache.GetStringAsync(Key(ownerEmail, correlationId), cancellationToken);
      return json is null ? null : JsonSerializer.Deserialize<PurchasePlanJobDto>(json);
    }
    catch (Exception error) when (error is not OperationCanceledException)
    {
      logger.LogError(error, "Could not read purchase plan {CorrelationId}", correlationId);
      return null;
    }
  }

  public async Task SetStatusAsync(string ownerEmail, Guid correlationId, string status,
    string? result = null, string? error = null, bool clearSensitiveData = false,
    CancellationToken cancellationToken = default)
  {
    var current = await GetAsync(ownerEmail, correlationId, cancellationToken);
    if (current is not null)
    {
      await SaveAsync(current with
      {
        Status = status,
        UpdatedAt = DateTimeOffset.UtcNow,
        Request = clearSensitiveData ? null : current.Request,
        UserAccessToken = clearSensitiveData ? null : current.UserAccessToken,
        Result = result,
        Error = error
      }, cancellationToken);
    }
    else
    {
      throw new InvalidOperationException("Purchase plan job was not found.");
    }
  }

  private Task SaveAsync(PurchasePlanJobDto job, CancellationToken cancellationToken) =>
    cache.SetStringAsync(Key(job.OwnerEmail, job.CorrelationId), JsonSerializer.Serialize(job),
      new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = _retention }, cancellationToken);

  private static string Key(string ownerEmail, Guid correlationId) =>
    $"purchase-plan:{ownerEmail.Trim().ToLowerInvariant()}:{correlationId:N}";
}
