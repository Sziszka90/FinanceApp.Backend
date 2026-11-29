using FinanceApp.Backend.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceApp.Backend.Infrastructure.EntityFramework.Common.Configurations;

public sealed class SavedPurchasePlanConfiguration : BaseEntityTypeConfiguration<SavedPurchasePlan>
{
  protected override void ConfigureSpecificProperties(EntityTypeBuilder<SavedPurchasePlan> builder)
  {
    builder.ToTable(nameof(SavedPurchasePlan));
    builder.Property(plan => plan.PlanJson).IsRequired().HasMaxLength(8000);
    builder.HasIndex(plan => new { plan.UserId, plan.SourceCorrelationId }).IsUnique();
    builder.HasIndex(plan => new { plan.UserId, plan.Created });
    builder.HasOne<User>()
      .WithMany()
      .HasForeignKey(plan => plan.UserId)
      .OnDelete(DeleteBehavior.Restrict);
  }
}
