using FinanceApp.Backend.Domain.Enums;

namespace FinanceApp.Backend.Application.Dtos.UserDtos;

public class CreateUserDto
{
  public string UserName { get; set; } = string.Empty;
  public string Email { get; set; } = string.Empty;
  public string Password { get; set; } = string.Empty;
  public CurrencyEnum BaseCurrency { get; set; }
  public decimal OpeningBalance { get; set; }
  public DateOnly OpeningBalanceAsOf { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
  public CurrencyEnum? OpeningBalanceCurrency { get; set; }
}
