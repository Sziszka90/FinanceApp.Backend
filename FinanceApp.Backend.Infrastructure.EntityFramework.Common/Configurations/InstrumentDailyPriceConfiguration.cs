using FinanceApp.Backend.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceApp.Backend.Infrastructure.EntityFramework.Common.Configurations;

public sealed class InstrumentDailyPriceConfiguration : BaseEntityTypeConfiguration<InstrumentDailyPrice>
{
  protected override void ConfigureSpecificProperties(EntityTypeBuilder<InstrumentDailyPrice> builder)
  {
    builder.ToTable(nameof(InstrumentDailyPrice));
    builder.Property(price => price.Open).HasColumnType("decimal(18,6)");
    builder.Property(price => price.High).HasColumnType("decimal(18,6)");
    builder.Property(price => price.Low).HasColumnType("decimal(18,6)");
    builder.Property(price => price.Close).HasColumnType("decimal(18,6)");
    builder.Property(price => price.DataSource).HasMaxLength(40).IsRequired();
    builder.HasIndex(price => new { price.InstrumentId, price.TradingDate, price.IsSplitAdjusted }).IsUnique();
    builder.HasIndex(price => new { price.InstrumentId, price.TradingDate });
    builder.HasOne<InvestmentInstrument>()
      .WithMany()
      .HasForeignKey(price => price.InstrumentId)
      .OnDelete(DeleteBehavior.Cascade);
  }
}
