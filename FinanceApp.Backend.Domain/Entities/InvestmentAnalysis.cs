using FinanceApp.Backend.Domain.Common;

namespace FinanceApp.Backend.Domain.Entities;

public sealed class InvestmentAnalysis : BaseEntity
{
  public Guid UserId { get; private set; }
  public Guid InstrumentId { get; private set; }
  public InvestmentInstrument Instrument { get; private set; } = null!;
  public string BenchmarkSymbol { get; private set; } = "SPY";
  public string AnalysisPeriod { get; private set; } = "30D";
  public DateOnly StartDate { get; private set; }
  public DateOnly EndDate { get; private set; }
  public string Status { get; private set; } = "Pending";
  public string? ResultJson { get; private set; }
  public string InputSnapshotJson { get; private set; } = "{}";
  public string? ModelConfigurationJson { get; private set; }
  public string? SkillVersionsJson { get; private set; }
  public string? ErrorMessage { get; private set; }
  public DateTimeOffset? CompletedAt { get; private set; }
  public string? WorkflowThreadId { get; private set; }

  private InvestmentAnalysis() { }

  public InvestmentAnalysis(Guid userId, Guid instrumentId, string benchmarkSymbol,
    string analysisPeriod, DateOnly startDate, DateOnly endDate, string workflowThreadId)
  {
    UserId = userId;
    InstrumentId = instrumentId;
    BenchmarkSymbol = InvestmentInstrument.NormalizeSymbol(benchmarkSymbol);
    AnalysisPeriod = analysisPeriod;
    StartDate = startDate;
    EndDate = endDate;
    WorkflowThreadId = workflowThreadId;
  }

  public void MarkRunning() => Status = "Running";

  public void SetInputSnapshot(string snapshotJson) => InputSnapshotJson = snapshotJson;

  public void Complete(string resultJson, string? modelConfigurationJson = null, string? skillVersionsJson = null)
  {
    Status = "Completed";
    ResultJson = resultJson;
    ErrorMessage = null;
    CompletedAt = DateTimeOffset.UtcNow;
    ModelConfigurationJson = modelConfigurationJson;
    SkillVersionsJson = skillVersionsJson;
  }

  public void Fail(string errorMessage)
  {
    Status = "Failed";
    ErrorMessage = errorMessage;
    CompletedAt = DateTimeOffset.UtcNow;
  }
}
