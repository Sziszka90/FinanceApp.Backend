using FinanceApp.Backend.Application.AuthApi.AuthCommands.Refresh;

namespace FinanceApp.Backend.Testing.Unit.ValidatorTests;

public sealed class RefreshCommandValidatorTests
{
  private readonly RefreshCommandValidator _validator = new();

  [Fact]
  public void Validate_RequiresRefreshToken()
  {
    var result = _validator.Validate(new RefreshCommand(string.Empty, CancellationToken.None));

    Assert.False(result.IsValid);
    Assert.Contains(result.Errors, error => error.ErrorMessage == "Refresh token is required.");
  }

  [Fact]
  public void Validate_AcceptsRefreshToken()
  {
    var result = _validator.Validate(new RefreshCommand("refresh-token", CancellationToken.None));

    Assert.True(result.IsValid);
  }
}
