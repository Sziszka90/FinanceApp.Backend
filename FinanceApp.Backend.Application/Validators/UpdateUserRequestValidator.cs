using FinanceApp.Backend.Application.Dtos.UserDtos;
using FluentValidation;

namespace FinanceApp.Backend.Application.Validators;

public class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
  public UpdateUserRequestValidator()
  {
    RuleFor(x => x.BaseCurrency)
      .IsInEnum();

    RuleFor(x => x.OpeningBalanceCurrency)
      .IsInEnum()
      .When(x => x.OpeningBalanceCurrency.HasValue);

    RuleFor(x => x.OpeningBalance)
      .Must(value => !value.HasValue || value.Value >= -9999999999999999.99m && value.Value <= 9999999999999999.99m);

    RuleFor(x => x.OpeningBalanceAsOf)
      .Must(value => !value.HasValue || value.Value >= new DateOnly(1900, 1, 1));
  }
}
