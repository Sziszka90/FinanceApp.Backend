using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using FinanceApp.Backend.Application.Abstraction.Services;
using FinanceApp.Backend.Application.Dtos.McpDtos;
using FinanceApp.Backend.Application.Dtos.TransactionGroupDtos;
using FinanceApp.Backend.Application.TransactionApi.TransactionQueries.GetMonthlyTransactionContext;
using FinanceApp.Backend.Application.TransactionGroupApi.TransactionGroupQueries.GetTopTransactionGroups;
using FinanceApp.Backend.Domain.Entities;
using FinanceApp.Backend.Domain.Enums;
using FinanceApp.Backend.Infrastructure.EntityFramework.Context;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;

namespace FinanceApp.Backend.Presentation.WebApi.Mcp;

[McpServerToolType]
public sealed class FinanceMcpTools
{
  private const int MAX_LOOPBACK_MONTHS = 12;
  private const int MAX_YEAR = 2100;

  private readonly IMediator _mediator;
  private readonly ILogger<FinanceMcpTools> _logger;
  private readonly FinanceAppDbContext _db;
  private readonly IUserService _users;
  private readonly IExchangeRateService _exchangeRates;

  public FinanceMcpTools(
    IMediator mediator,
    ILogger<FinanceMcpTools> logger,
    FinanceAppDbContext db,
    IUserService users,
    IExchangeRateService exchangeRates)
  {
    _mediator = mediator;
    _logger = logger;
    _db = db;
    _users = users;
    _exchangeRates = exchangeRates;
  }

  [McpServerTool(Name = "get_purchase_planning_context", Title = "Get Purchase Planning Context",
    Destructive = false, Idempotent = true, OpenWorld = false, ReadOnly = true, UseStructuredContent = true)]
  [Description("Returns the authenticated user's current balance calculated from the full history since its opening date, plus only the last three calendar months of dated transactions for surplus and spending analysis. Also converts the proposed price into the user's base currency using the latest available rate. Read only.")]
  public async Task<PurchasePlanningContext> GetPurchasePlanningContext(
    [Range(typeof(decimal), "0.01", "999999999999.99")] decimal price,
    [Description("Three-letter purchase currency: EUR, USD, GBP, or HUF.")] string currency,
    CancellationToken cancellationToken = default)
  {
    if (!Enum.TryParse<CurrencyEnum>(currency, true, out var parsedCurrency) ||
        parsedCurrency is CurrencyEnum.XXX || !Enum.IsDefined(parsedCurrency))
    {
      throw new ArgumentException("Unsupported purchase currency.", nameof(currency));
    }

    if (price is <= 0 or > 999999999999.99m)
    {
      throw new ArgumentOutOfRangeException(nameof(price));
    }

    var active = await _users.GetActiveUserAsync(cancellationToken);
    if (!active.IsSuccess || active.Data is null)
    {
      throw new UnauthorizedAccessException("Could not resolve the authenticated user for purchase planning.");
    }

    var user = active.Data;
    var now = DateTimeOffset.UtcNow;
    var transactions = await _db.Transaction.AsNoTracking()
      .Include(t => t.TransactionGroup)
      .Where(t => t.UserId == user.Id && t.TransactionDate <= now)
      .OrderBy(t => t.TransactionDate).ToListAsync(cancellationToken);
    var from = user.OpeningBalanceAsOf;
    var history = transactions.Where(t => from is null || DateOnly.FromDateTime(t.TransactionDate.UtcDateTime) >= from).ToList();
    var openingBalanceCurrency = user.OpeningBalanceCurrency ?? user.BaseCurrency;
    var openingBalance = user.OpeningBalance;
    if (openingBalance != 0m && openingBalanceCurrency != user.BaseCurrency)
    {
      var openingBalanceDate = new DateTimeOffset(
        from?.ToDateTime(TimeOnly.MinValue) ?? now.UtcDateTime, TimeSpan.Zero);
      var openingBalanceConversion = await _exchangeRates.ConvertAmountAsync(
        openingBalance, openingBalanceDate, openingBalanceCurrency.ToString(), user.BaseCurrency.ToString(),
        cancellationToken);
      if (!openingBalanceConversion.IsSuccess)
      {
        throw new InvalidOperationException("Opening balance conversion is unavailable.");
      }

      openingBalance = openingBalanceConversion.Data;
    }

    var balance = openingBalance;
    var windowStart = new DateOnly(now.Year, now.Month, 1).AddMonths(-2);
    var recentHistory = new List<PurchasePlanningTransaction>();
    foreach (var transaction in history)
    {
      decimal amount;
      if (transaction.Value.Currency == user.BaseCurrency)
      {
        amount = transaction.Value.Amount;
      }
      else if (user.BaseCurrency == CurrencyEnum.EUR)
      {
        amount = transaction.ValueInBaseCurrency;
      }
      else
      {
        var conversion = await _exchangeRates.ConvertAmountAsync(
          transaction.Value.Amount, transaction.TransactionDate,
          transaction.Value.Currency.ToString(), user.BaseCurrency.ToString(), cancellationToken);
        if (!conversion.IsSuccess)
        {
          throw new InvalidOperationException("Transaction currency conversion is unavailable.");
        }

        amount = conversion.Data;
      }

      if (transaction.TransactionType == TransactionTypeEnum.Income)
      {
        balance += amount;
      }
      else if (transaction.TransactionType == TransactionTypeEnum.Expense)
      {
        balance -= amount;
      }

      if (DateOnly.FromDateTime(transaction.TransactionDate.UtcDateTime) >= windowStart)
      {
        recentHistory.Add(new PurchasePlanningTransaction(transaction.TransactionDate,
          transaction.TransactionType?.ToString() ?? "Unknown", amount,
          transaction.TransactionGroup?.Name ?? "Uncategorized"));
      }
    }

    var convertedPrice = price;
    if (parsedCurrency != user.BaseCurrency)
    {
      var conversion = await _exchangeRates.ConvertAmountAsync(
        price, now, parsedCurrency.ToString(), user.BaseCurrency.ToString(), cancellationToken);
      if (!conversion.IsSuccess)
      {
        throw new InvalidOperationException("Purchase currency conversion is unavailable.");
      }

      convertedPrice = conversion.Data;
    }

    var asOf = history.Count > 0 ? history[^1].TransactionDate :
      new DateTimeOffset(from?.ToDateTime(TimeOnly.MinValue) ?? now.UtcDateTime, TimeSpan.Zero);
    return new PurchasePlanningContext(user.BaseCurrency.ToString(), Math.Round(balance, 2), asOf,
      from, windowStart, 3, Math.Round(convertedPrice, 2), now, recentHistory);
  }

  [McpServerTool(
    Name = "get_top_transaction_groups",
    Title = "Get Top Transaction Groups",
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    UseStructuredContent = true)]
  [Description("Returns the user's transaction group totals for an inclusive date range, converted to the user's base currency.")]
  public async Task<List<TopTransactionGroupDto>> GetTopTransactionGroups(
    [Description("Start of the transaction date range, inclusive.")] DateTimeOffset startDate,
    [Description("End of the transaction date range, inclusive.")] DateTimeOffset endDate,
    [Range(1, 20), Description("Maximum number of groups to return. Choose between 1 and 20.")] int top = 10,
    CancellationToken cancellationToken = default)
  {
    if (startDate > endDate)
    {
      throw new ArgumentException("startDate must be earlier than or equal to endDate.");
    }

    if (top is < 1 or > 20)
    {
      throw new ArgumentOutOfRangeException(nameof(top), "top must be between 1 and 20.");
    }

    var result = await _mediator.Send(
      new GetTopTransactionGroupsQuery(startDate, endDate, UserId: null, Top: top),
      cancellationToken);

    if (!result.IsSuccess || result.Data is null)
    {
      _logger.LogWarning("Could not retrieve top transaction groups for the authenticated user: {Error}", result.ApplicationError?.Message);
      throw new InvalidOperationException("Could not retrieve transaction groups for the authenticated user.");
    }

    return result.Data;
  }

  [McpServerTool(
    Name = "get_monthly_transaction_context",
    Title = "Get Monthly Transaction Context",
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    UseStructuredContent = true)]
  [Description("Returns the authenticated user's transactions for the selected month and the requested preceding months, converted to the user's base currency. Use this context to compare spending, spot unusually large transactions, identify recurring payments, and compare income with expenses.")]
  public async Task<MonthlyTransactionContext> GetMonthlyTransactionContext(
    [Range(2000, MAX_YEAR), Description("Calendar year of the selected month.")] int year,
    [Range(1, 12), Description("Calendar month number, from 1 to 12.")] int month,
    [Range(1, MAX_LOOPBACK_MONTHS), Description("Number of complete months before the selected month to include, from 1 to 12. Defaults to 6.")] int lookbackMonths = 6,
    CancellationToken cancellationToken = default)
  {
    if (year is < 2000 or > MAX_YEAR)
    {
      throw new ArgumentOutOfRangeException(nameof(year), $"year must be between 2000 and {MAX_YEAR}.");
    }

    if (month is < 1 or > 12)
    {
      throw new ArgumentOutOfRangeException(nameof(month), "month must be between 1 and 12.");
    }

    if (lookbackMonths is < 1 or > MAX_LOOPBACK_MONTHS)
    {
      throw new ArgumentOutOfRangeException(nameof(lookbackMonths), $"lookbackMonths must be between 1 and {MAX_LOOPBACK_MONTHS}.");
    }

    var result = await _mediator.Send(
      new GetMonthlyTransactionContextQuery(year, month, lookbackMonths),
      cancellationToken);

    if (!result.IsSuccess || result.Data is null)
    {
      _logger.LogWarning("Could not retrieve monthly transaction context: {Error}", result.ApplicationError?.Message);
      throw new InvalidOperationException("Could not retrieve monthly transaction context for the authenticated user.");
    }

    return result.Data;
  }
}
