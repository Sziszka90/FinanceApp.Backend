using FinanceApp.Backend.Application.Dtos.UserDtos;
using FluentValidation;

namespace FinanceApp.Backend.Application.Validators;

public class CreateUserDtoValidator : AbstractValidator<CreateUserDto>
{
  public CreateUserDtoValidator()
  {
    RuleFor(x => x.UserName)
      .NotEmpty();
    RuleFor(x => x.Password)
      .NotEmpty()
      .WithMessage("Password cannot be empty.")
      .MinimumLength(8)
      .WithMessage("Password must be at least 8 characters long.")
      .Matches("[A-Z]")
      .WithMessage("Password must contain at least one uppercase letter.")
      .Matches("[a-z]")
      .WithMessage("Password must contain at least one lowercase letter.")
      .Matches("[0-9]")
      .WithMessage("Password must contain at least one digit.")
      .Matches("[^a-zA-Z0-9]")
      .WithMessage("Password must contain at least one special character.");
    RuleFor(x => x.Email)
      .NotEmpty()
      .WithMessage("Email cannot be empty.")
      .EmailAddress()
      .WithMessage("A valid email address is required.");

    RuleFor(x => x.BaseCurrency)
      .IsInEnum();

    RuleFor(x => x.OpeningBalance)
      .InclusiveBetween(-9999999999999999.99m, 9999999999999999.99m);

    RuleFor(x => x.OpeningBalanceAsOf)
      .GreaterThanOrEqualTo(new DateOnly(1900, 1, 1));

    RuleFor(x => x.OpeningBalanceCurrency)
      .IsInEnum()
      .When(x => x.OpeningBalanceCurrency.HasValue);
  }
}
