using FinanceApp.Backend.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceApp.Backend.Infrastructure.EntityFramework.Common.Configurations;

public sealed class InvestmentInstrumentConfiguration : BaseEntityTypeConfiguration<InvestmentInstrument>
{
  protected override void ConfigureSpecificProperties(EntityTypeBuilder<InvestmentInstrument> builder)
  {
    builder.ToTable(nameof(InvestmentInstrument));
    builder.Property(item => item.Symbol).HasMaxLength(20).IsRequired();
    builder.HasIndex(item => item.Symbol).IsUnique();
    builder.Property(item => item.CompanyName).HasMaxLength(200).IsRequired();
    builder.Property(item => item.Exchange).HasMaxLength(50).IsRequired();
    builder.Property(item => item.Sector).HasMaxLength(100);
    builder.Property(item => item.Currency).HasMaxLength(3).IsRequired();
    builder.Property(item => item.Cik).HasMaxLength(10);
  }
}
