using FinanceApp.Backend.Domain.Common;

namespace FinanceApp.Backend.Domain.Entities;

public sealed class SavedPurchasePlan : BaseEntity
{
  public Guid UserId { get; private set; }
  public Guid SourceCorrelationId { get; private set; }
  public string PlanJson { get; private set; } = string.Empty;

  private SavedPurchasePlan() { }

  public SavedPurchasePlan(Guid userId, Guid sourceCorrelationId, string planJson)
  {
    UserId = userId;
    SourceCorrelationId = sourceCorrelationId;
    PlanJson = planJson;
  }
}
