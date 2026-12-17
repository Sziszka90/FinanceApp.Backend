using FinanceApp.Backend.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceApp.Backend.Infrastructure.EntityFramework.Common.Configurations;

public sealed class InvestmentAnalysisConfiguration : BaseEntityTypeConfiguration<InvestmentAnalysis>
{
  protected override void ConfigureSpecificProperties(EntityTypeBuilder<InvestmentAnalysis> builder)
  {
    builder.ToTable(nameof(InvestmentAnalysis));
    builder.Property(analysis => analysis.BenchmarkSymbol).HasMaxLength(20).IsRequired();
    builder.Property(analysis => analysis.AnalysisPeriod).HasMaxLength(4).IsRequired();
    builder.Property(analysis => analysis.Status).HasMaxLength(20).IsRequired();
    builder.Property(analysis => analysis.ResultJson);
    builder.Property(analysis => analysis.InputSnapshotJson).IsRequired();
    builder.Property(analysis => analysis.ModelConfigurationJson);
    builder.Property(analysis => analysis.SkillVersionsJson);
    builder.Property(analysis => analysis.ErrorMessage).HasMaxLength(1000);
    builder.Property(analysis => analysis.WorkflowThreadId).HasMaxLength(100);
    builder.HasIndex(analysis => new { analysis.UserId, analysis.Created });
    builder.HasOne(analysis => analysis.Instrument)
      .WithMany()
      .HasForeignKey(analysis => analysis.InstrumentId)
      .OnDelete(DeleteBehavior.Restrict);
    builder.HasOne<User>()
      .WithMany()
      .HasForeignKey(analysis => analysis.UserId)
      .OnDelete(DeleteBehavior.Cascade);
  }
}
