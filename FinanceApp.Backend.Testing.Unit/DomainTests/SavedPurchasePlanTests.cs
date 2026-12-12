using FinanceApp.Backend.Domain.Entities;

namespace FinanceApp.Backend.Testing.Unit.DomainTests;

public class SavedPurchasePlanTests
{
  [Fact]
  public void Constructor_SetsUserCorrelationAndPlan()
  {
    // arrange
    var userId = Guid.NewGuid();
    var sourceCorrelationId = Guid.NewGuid();
    const string planJson = "{\"item\":\"coffee machine\"}";

    // act
    var plan = new SavedPurchasePlan(userId, sourceCorrelationId, planJson);

    // assert
    Assert.Equal(userId, plan.UserId);
    Assert.Equal(sourceCorrelationId, plan.SourceCorrelationId);
    Assert.Equal(planJson, plan.PlanJson);
    Assert.NotEqual(Guid.Empty, plan.Id);
  }
}
