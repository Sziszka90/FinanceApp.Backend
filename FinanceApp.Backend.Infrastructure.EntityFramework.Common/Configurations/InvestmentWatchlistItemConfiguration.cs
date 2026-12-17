using FinanceApp.Backend.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceApp.Backend.Infrastructure.EntityFramework.Common.Configurations;

public sealed class InvestmentWatchlistItemConfiguration : BaseEntityTypeConfiguration<InvestmentWatchlistItem>
{
  protected override void ConfigureSpecificProperties(EntityTypeBuilder<InvestmentWatchlistItem> builder)
  {
    builder.ToTable(nameof(InvestmentWatchlistItem));
    builder.HasIndex(item => new { item.UserId, item.InstrumentId }).IsUnique();
    builder.HasOne(item => item.Instrument)
      .WithMany()
      .HasForeignKey(item => item.InstrumentId)
      .OnDelete(DeleteBehavior.Cascade);
    builder.HasOne<User>()
      .WithMany()
      .HasForeignKey(item => item.UserId)
      .OnDelete(DeleteBehavior.Cascade);
  }
}
