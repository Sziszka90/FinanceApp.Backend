using FinanceApp.Backend.Domain.Common;
using FinanceApp.Backend.Domain.Enums;

namespace FinanceApp.Backend.Domain.Entities;

public class User : BaseEntity
{
  /// <summary>
  /// User name of the user
  /// </summary>
  public string UserName { get; set; }

  /// <summary>
  /// Email of the user
  /// </summary>
  public string Email { get; set; } = string.Empty;

  /// <summary>
  /// Indicates whether the user's email is confirmed
  /// </summary>
  public bool IsEmailConfirmed { get; set; } = false;

  /// <summary>
  /// Password hash of the user
  /// </summary>
  public string PasswordHash { get; set; }

  /// <summary>
  /// Base currency of the user
  /// </summary>
  public CurrencyEnum BaseCurrency { get; set; }

  /// <summary>
  /// User's starting balance, denominated in OpeningBalanceCurrency.
  /// </summary>
  public decimal OpeningBalance { get; set; }

  /// <summary>
  /// Currency of the opening balance. Older accounts may not have this value set.
  /// </summary>
  public CurrencyEnum? OpeningBalanceCurrency { get; set; }

  /// <summary>
  /// Date the opening balance applies to.
  /// </summary>
  public DateOnly? OpeningBalanceAsOf { get; set; }

  /// <summary>
  /// Reset password token for the user
  /// </summary>
  public string? ResetPasswordToken { get; set; }

  /// <summary>
  /// Expiration time for the reset password token
  /// </summary>
  public DateTimeOffset? ResetPasswordTokenExpiration { get; set; }

  /// <summary>
  /// Email confirmation token for the user
  /// </summary>
  public string? EmailConfirmationToken { get; set; }

  /// <summary>
  /// Expiration time for the email confirmation token
  /// </summary>
  public DateTimeOffset? EmailConfirmationTokenExpiration { get; set; }

  public User(
    string userName,
    string email,
    string passwordHash,
    CurrencyEnum baseCurrency,
    decimal openingBalance = 0m,
    DateOnly? openingBalanceAsOf = null,
    CurrencyEnum? openingBalanceCurrency = null)
  {
    UserName = userName;
    Email = email;
    PasswordHash = passwordHash;
    BaseCurrency = baseCurrency;
    OpeningBalance = openingBalance;
    OpeningBalanceAsOf = openingBalanceAsOf;
    OpeningBalanceCurrency = openingBalanceCurrency ?? baseCurrency;
  }

  /// <summary>
  /// ONLY FOR TESTING PURPOSES
  /// </summary>
  internal User(Guid? userId, string userName, string email, bool isEmailConfirmed, string passwordHash, CurrencyEnum baseCurrency)
  {
    Id = userId ?? Guid.NewGuid();
    UserName = userName;
    Email = email;
    IsEmailConfirmed = isEmailConfirmed;
    PasswordHash = passwordHash;
    BaseCurrency = baseCurrency;
  }

  public void Update(
    string? userName,
    string? passwordHash,
    CurrencyEnum? baseCurrency,
    decimal? openingBalance = null,
    DateOnly? openingBalanceAsOf = null,
    CurrencyEnum? openingBalanceCurrency = null)
  {
    UserName = userName ?? UserName;
    PasswordHash = passwordHash ?? PasswordHash;
    BaseCurrency = baseCurrency ?? BaseCurrency;
    OpeningBalance = openingBalance ?? OpeningBalance;
    OpeningBalanceAsOf = openingBalanceAsOf ?? OpeningBalanceAsOf;
    OpeningBalanceCurrency = openingBalanceCurrency ?? OpeningBalanceCurrency ?? BaseCurrency;
  }

  public void UpdatePassword(string passwordHash)
  {
    PasswordHash = passwordHash;
  }

  public void SetResetPasswordToken(string token, DateTimeOffset expiration)
  {
    ResetPasswordToken = token;
    ResetPasswordTokenExpiration = expiration;
  }

  public void SetEmailConfirmationToken(string token, DateTimeOffset expiration)
  {
    EmailConfirmationToken = token;
    EmailConfirmationTokenExpiration = expiration;
  }

  public void InvalidateResetPasswordToken()
  {
    ResetPasswordToken = null;
    ResetPasswordTokenExpiration = null;
  }

  public void InvalidateEmailConfirmationToken()
  {
    EmailConfirmationToken = null;
    EmailConfirmationTokenExpiration = null;
  }

  public void ConfirmEmail()
  {
    IsEmailConfirmed = true;
  }
}
