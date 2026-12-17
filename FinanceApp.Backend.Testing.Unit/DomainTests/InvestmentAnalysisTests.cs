using FinanceApp.Backend.Domain.Entities;

namespace FinanceApp.Backend.Testing.Unit.DomainTests;

public sealed class InvestmentAnalysisTests
{
  [Fact]
  public void Analysis_RecordsSnapshotAndTransitionsToCompleted()
  {
    var analysis = new InvestmentAnalysis(Guid.NewGuid(), Guid.NewGuid(), "spy", "30D",
      new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 30), "thread-123");
    analysis.SetInputSnapshot("{\"prices\":[]}");
    analysis.MarkRunning();
    analysis.Complete("{\"outlook\":\"Neutral\"}", "{\"provider\":\"Azure OpenAI\"}", "{\"market-analysis\":\"hash\"}");

    Assert.Equal("SPY", analysis.BenchmarkSymbol);
    Assert.Equal("Completed", analysis.Status);
    Assert.Equal("{\"prices\":[]}", analysis.InputSnapshotJson);
    Assert.NotNull(analysis.CompletedAt);
    Assert.NotNull(analysis.ModelConfigurationJson);
    Assert.NotNull(analysis.SkillVersionsJson);
  }

  [Fact]
  public void FailedAnalysis_StoresBoundedFailureState()
  {
    var analysis = new InvestmentAnalysis(Guid.NewGuid(), Guid.NewGuid(), "SPY", "1D",
      new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 2), "thread-456");
    analysis.Fail("provider failed");

    Assert.Equal("Failed", analysis.Status);
    Assert.Equal("provider failed", analysis.ErrorMessage);
    Assert.NotNull(analysis.CompletedAt);
  }
}
