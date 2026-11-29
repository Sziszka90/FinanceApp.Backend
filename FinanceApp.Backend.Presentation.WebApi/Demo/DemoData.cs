using FinanceApp.Backend.Domain.Entities;
using FinanceApp.Backend.Domain.Enums;
using FinanceApp.Backend.Infrastructure.EntityFramework.Context;
using Microsoft.EntityFrameworkCore;

namespace FinanceApp.Backend.Presentation.WebApi.Demo;

public static class DemoData
{
  public const string EMAIL = "demo@financeapp.example";
  public static readonly Guid UserId = Guid.Parse("dd9db804-32e6-4b63-b290-a320cb9d0c11");
  private const int DEMO_HISTORY_MONTHS = 5;
  public const decimal OPENINGBALANCE = 3000m;

  // Groceries are essential and deliberately excluded from savings suggestions.
  public static readonly IReadOnlyDictionary<string, string> SpendingGroups = new Dictionary<string, string>
  {
    ["Salary"] = "Monthly salary and employment income.",
    ["Rent"] = "Monthly rent and housing costs.",
    ["Utilities"] = "Electricity, water, heating, and other household utilities.",
    ["Groceries"] = "Food and household grocery purchases.",
    ["Transport"] = "Public transport, fuel, and commuting costs.",
    ["Insurance"] = "Insurance premiums and coverage costs.",
    ["Dining out"] = "Restaurants, cafés, and takeaway meals.",
    ["Entertainment"] = "Movies, events, games, and other leisure activities.",
    ["Shopping"] = "Clothing, household goods, and personal purchases."
  };

  public static readonly IReadOnlyDictionary<string, string> SpendingGroupIcons = new Dictionary<string, string>
  {
    ["Salary"] = "fa-solid fa-sack-dollar",
    ["Rent"] = "fa-solid fa-house",
    ["Utilities"] = "fa-solid fa-plug",
    ["Groceries"] = "fa-solid fa-cart-shopping",
    ["Transport"] = "fa-solid fa-train",
    ["Insurance"] = "fa-solid fa-money-bill",
    ["Dining out"] = "fa-solid fa-utensils",
    ["Entertainment"] = "fa-solid fa-gamepad",
    ["Shopping"] = "fa-solid fa-bag-shopping"
  };

  public static async Task SeedAsync(FinanceAppDbContext db, CancellationToken cancellationToken = default)
  {
    var now = DateTimeOffset.UtcNow;
    var currentMonth = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
    var openingBalanceAsOf = currentMonth.AddMonths(-(DEMO_HISTORY_MONTHS - 1));
    var user = await db.User.SingleOrDefaultAsync(u => u.Id == UserId || u.Email == EMAIL, cancellationToken);
    if (user is null)
    {
      // The account cannot be signed into with a published password.
      user = new User("FinanceApp Demo", EMAIL, BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString("N")),
        CurrencyEnum.EUR, OPENINGBALANCE, DateOnly.FromDateTime(openingBalanceAsOf.UtcDateTime), CurrencyEnum.EUR);
      user.UpdateId(UserId);
      user.ConfirmEmail();
      db.User.Add(user);
    }
    else
    {
      if (user.Id != UserId)
      {
        throw new InvalidOperationException("The demo identity conflicts with an existing user.");
      }

      user.Email = EMAIL;
      user.Update("FinanceApp Demo", BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString("N")),
        CurrencyEnum.EUR, OPENINGBALANCE, DateOnly.FromDateTime(openingBalanceAsOf.UtcDateTime), CurrencyEnum.EUR);
      user.ResetPasswordToken = null;
      user.ResetPasswordTokenExpiration = null;
      user.EmailConfirmationToken = null;
      user.EmailConfirmationTokenExpiration = null;

      if (!user.IsEmailConfirmed)
      {
        user.ConfirmEmail();
      }
    }

    var existingGroups = await db.TransactionGroup.Where(g => g.User.Id == UserId).ToListAsync(cancellationToken);
    var groups = new Dictionary<string, TransactionGroup>();
    foreach (var (name, description) in SpendingGroups)
    {
      var group = existingGroups.FirstOrDefault(g => g.Name == name);
      if (group is null)
      {
        group = new TransactionGroup(name, description, SpendingGroupIcons[name], user);
        db.TransactionGroup.Add(group);
      }
      else if (group.Description != description || group.GroupIcon != SpendingGroupIcons[name])
      {
        group.Update(name, description, SpendingGroupIcons[name]);
      }
      groups.Add(name, group);
    }

    var expected = new List<(string Name, decimal Amount, TransactionTypeEnum Type, string? Group, DateTimeOffset Date)>();

    for (var month = 0; month < DEMO_HISTORY_MONTHS; month++)
    {
      var first = openingBalanceAsOf.AddMonths(month);
      Add("InfoTech Corp. - Salary", 3200m, TransactionTypeEnum.Income, "Salary", 2);
      Add("Danube Homes - Rent", 1050m, TransactionTypeEnum.Expense, "Rent", 3);
      Add("E.ON - Utilities", 180m + month % 3 * 12m, TransactionTypeEnum.Expense, "Utilities", 5);
      Add("Tesco", 390m + month % 4 * 15m, TransactionTypeEnum.Expense, "Groceries", 9);
      Add("Budapest Transit Pass", 95m, TransactionTypeEnum.Expense, "Transport", 11);
      Add("Allianz - Insurance", 85m, TransactionTypeEnum.Expense, "Insurance", 13);
      Add("McDonald's", 180m + month % 3 * 20m, TransactionTypeEnum.Expense, "Dining out", 17);
      Add("Netflix", 15.99m, TransactionTypeEnum.Expense, "Entertainment", 20);
      Add("Cinema City", 94.01m + month % 4 * 15m, TransactionTypeEnum.Expense, "Entertainment", 21);
      Add("Amazon", 130m + month % 5 * 18m, TransactionTypeEnum.Expense, "Shopping", 25);

      void Add(string name, decimal amount, TransactionTypeEnum type, string? group, int day)
      {
        var transactionDate = first.AddDays(day - 1);
        if (transactionDate > now)
        {
          transactionDate = now;
        }
        expected.Add((name, amount, type, group, transactionDate));
      }
    }

    var existingTransactions = await db.Transaction.Include(t => t.TransactionGroup)
      .Where(t => t.UserId == UserId).ToListAsync(cancellationToken);
    foreach (var entry in expected)
    {
      var matches = existingTransactions.Where(t => t.Name == entry.Name && t.TransactionDate == entry.Date).ToList();
      var transaction = matches.FirstOrDefault();
      foreach (var duplicate in matches.Skip(1))
      {
        db.Transaction.Remove(duplicate);
      }

      if (transaction is null)
      {
        db.Transaction.Add(new Transaction(entry.Name, "Synthetic demo transaction", entry.Type,
          new Money { Amount = entry.Amount, Currency = CurrencyEnum.EUR }, entry.Amount,
          entry.Group is null ? null : groups[entry.Group], entry.Date, user));
      }
      else if (transaction.Description != "Synthetic demo transaction" || transaction.TransactionType != entry.Type || transaction.Value.Amount != entry.Amount ||
               transaction.Value.Currency != CurrencyEnum.EUR || transaction.ValueInBaseCurrency != entry.Amount ||
               transaction.TransactionGroupId != (entry.Group is null ? null : groups[entry.Group].Id))
      {
        transaction.Update(entry.Name, "Synthetic demo transaction",
          new Money { Amount = entry.Amount, Currency = CurrencyEnum.EUR }, entry.Amount,
          entry.Type, entry.Date, entry.Group is null ? null : groups[entry.Group]);
      }
    }

    // The shared account always contains only the published synthetic history.
    foreach (var unexpected in existingTransactions.Where(t => !expected.Any(e => e.Name == t.Name && e.Date == t.TransactionDate)))
    {
      db.Transaction.Remove(unexpected);
    }

    foreach (var extra in existingGroups.Where(g => !groups.Values.Contains(g)))
    {
      db.TransactionGroup.Remove(extra);
    }

    await db.SaveChangesAsync(cancellationToken);
  }
}
