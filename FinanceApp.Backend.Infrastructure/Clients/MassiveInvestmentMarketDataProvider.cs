using System.Globalization;
using System.Net;
using System.Text.Json;
using FinanceApp.Backend.Application.Abstraction.Clients;
using FinanceApp.Backend.Application.Models.Investments;
using FinanceApp.Backend.Domain.Options;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;

namespace FinanceApp.Backend.Infrastructure.Clients;

public sealed class MassiveInvestmentMarketDataProvider : IInvestmentMarketDataProvider
{
  private readonly HttpClient _http;
  private readonly InvestmentMarketDataSettings _settings;
  private readonly IInvestmentMarketDataRateLimiter _rateLimiter;
  private readonly IDistributedCache _cache;

  public MassiveInvestmentMarketDataProvider(HttpClient http, IOptions<InvestmentMarketDataSettings> settings,
    IInvestmentMarketDataRateLimiter rateLimiter, IDistributedCache cache)
  {
    _http = http; _settings = settings.Value; _rateLimiter = rateLimiter; _cache = cache;
    if (string.IsNullOrWhiteSpace(_settings.MassiveApiKey))
    {
      throw new InvalidOperationException("MASSIVE_API_KEY is required when ProviderMode is MassivePersonal.");
    }

    _http.BaseAddress = new Uri(_settings.MassiveBaseUrl.TrimEnd('/') + "/");
  }

  public string Name => "Massive";

  public async Task<IReadOnlyList<MarketInstrumentSearchResult>> SearchInstrumentsAsync(string query,
    CancellationToken cancellationToken)
  {
    var needle = query.Trim();
    if (needle.Length < 2)
    {
      return [];
    }

    var cacheKey = $"massive:tickers:search:{needle.ToUpperInvariant()}";
    if (_settings.CacheProviderResponses)
    {
      var cached = await _cache.GetStringAsync(cacheKey, cancellationToken);
      if (!string.IsNullOrWhiteSpace(cached))
      {
        return JsonSerializer.Deserialize<List<MarketInstrumentSearchResult>>(cached) ?? [];
      }
    }

    var path = $"v3/reference/tickers?market=stocks&locale=us&active=true&order=asc&sort=ticker&limit=20&search={Uri.EscapeDataString(needle)}";
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    timeout.CancelAfter(TimeSpan.FromSeconds(15));
    try
    {
      using var document = await GetJsonAsync(path, timeout.Token, includeAdjusted: false);
      var results = new List<MarketInstrumentSearchResult>();
      if (document.RootElement.TryGetProperty("results", out var rows) && rows.ValueKind == JsonValueKind.Array)
      {
        foreach (var row in rows.EnumerateArray())
        {
          var symbol = String(row, "ticker");
          if (string.IsNullOrWhiteSpace(symbol))
          {
            continue;
          }

          results.Add(new MarketInstrumentSearchResult(symbol, String(row, "name", symbol),
            String(row, "primary_exchange"), Currency(row), StringOrNull(row, "cik")));
        }
      }

      if (_settings.CacheProviderResponses)
      {
        await _cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(results), new DistributedCacheEntryOptions
        { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15) }, timeout.Token);
      }

      return results;
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
      throw new TimeoutException("Massive ticker search exceeded its 15-second time limit.");
    }
  }

  public Task<IReadOnlyList<DailyMarketPriceBar>> GetHistoricalPricesAsync(string symbol, DateOnly from, DateOnly to,
    CancellationToken cancellationToken) => CachedAsync($"massive:history:{symbol}:{from}:{to}", async () =>
  {
    var path = $"v2/aggs/ticker/{Uri.EscapeDataString(symbol)}/range/1/day/{from:yyyy-MM-dd}/{to:yyyy-MM-dd}";
    using var document = await GetJsonAsync(path, cancellationToken);
    return ReadBars(document.RootElement, symbol);
  }, cancellationToken);

  public Task<IReadOnlyList<DailyMarketPriceBar>> GetGroupedDailyPricesAsync(DateOnly tradingDate,
    CancellationToken cancellationToken) => CachedAsync($"massive:grouped:{tradingDate}", async () =>
  {
    var path = $"v2/aggs/grouped/locale/us/market/stocks/{tradingDate:yyyy-MM-dd}";
    using var document = await GetJsonAsync(path, cancellationToken);
    return ReadBars(document.RootElement, string.Empty);
  }, cancellationToken);

  private async Task<IReadOnlyList<DailyMarketPriceBar>> CachedAsync(string key,
    Func<Task<IReadOnlyList<DailyMarketPriceBar>>> get, CancellationToken token)
  {
    if (_settings.CacheProviderResponses)
    {
      var cached = await _cache.GetStringAsync(key, token);
      if (!string.IsNullOrWhiteSpace(cached))
      {
        return JsonSerializer.Deserialize<List<DailyMarketPriceBar>>(cached) ?? [];
      }
    }
    var values = await get();
    if (_settings.CacheProviderResponses)
    {
      await _cache.SetStringAsync(key, JsonSerializer.Serialize(values), new DistributedCacheEntryOptions
      { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30) }, token);
    }

    return values;
  }

  private async Task<JsonDocument> GetJsonAsync(string path, CancellationToken cancellationToken, bool includeAdjusted = true)
  {
    Exception? lastError = null;
    for (var attempt = 0; attempt < 3; attempt++)
    {
      await _rateLimiter.WaitForSlotAsync(cancellationToken);
      var separator = path.Contains('?') ? '&' : '?';
      var adjusted = includeAdjusted ? "adjusted=true&" : string.Empty;
      using var response = await _http.GetAsync($"{path}{separator}{adjusted}apiKey={Uri.EscapeDataString(_settings.MassiveApiKey)}",
        HttpCompletionOption.ResponseHeadersRead, cancellationToken);
      if (response.IsSuccessStatusCode)
      {
        return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
      }

      var error = new HttpRequestException($"Massive returned HTTP {(int)response.StatusCode}.", null, response.StatusCode);
      lastError = error;
      if (response.StatusCode != HttpStatusCode.TooManyRequests && (int)response.StatusCode < 500)
      {
        throw error;
      }

      if (attempt < 2)
      {
        await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt + 1)), cancellationToken);
      }
    }
    throw lastError ?? new HttpRequestException("Massive request failed after bounded retries.");
  }

  private static IReadOnlyList<DailyMarketPriceBar> ReadBars(JsonElement root, string fallbackSymbol)
  {
    if (!root.TryGetProperty("results", out var rows) || rows.ValueKind != JsonValueKind.Array)
    {
      return [];
    }

    var output = new List<DailyMarketPriceBar>(rows.GetArrayLength());
    foreach (var row in rows.EnumerateArray())
    {
      if (!row.TryGetProperty("t", out var time) || !TryInteger(time, out var timestamp) ||
          !row.TryGetProperty("c", out var close) || !TryDecimal(close, out var closeValue))
      {
        continue;
      }

      var date = DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeMilliseconds(timestamp).UtcDateTime);
      var symbol = row.TryGetProperty("T", out var ticker) ? ticker.GetString() ?? fallbackSymbol : fallbackSymbol;
      output.Add(new DailyMarketPriceBar(symbol,
        date, Decimal(row, "o"), Decimal(row, "h"), Decimal(row, "l"), closeValue,
        row.TryGetProperty("v", out var volume) && TryInteger(volume, out var parsedVolume) ? parsedVolume : 0,
        IsSplitAdjusted: true));
    }
    return output;
  }

  private static decimal Decimal(JsonElement value, string property) =>
    value.TryGetProperty(property, out var item) && TryDecimal(item, out var result) ? result : 0m;

  private static bool TryDecimal(JsonElement value, out decimal result)
  {
    if (value.ValueKind == JsonValueKind.Number)
    {
      return decimal.TryParse(value.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture, out result);
    }

    if (value.ValueKind == JsonValueKind.String)
    {
      return decimal.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out result);
    }

    result = 0m;
    return false;
  }

  private static bool TryInteger(JsonElement value, out long result)
  {
    if (!TryDecimal(value, out var number) || number < long.MinValue || number > long.MaxValue)
    {
      result = 0;
      return false;
    }
    result = decimal.ToInt64(decimal.Truncate(number));
    return true;
  }

  private static string String(JsonElement value, string property, string fallback = "") =>
    value.TryGetProperty(property, out var item) && item.ValueKind == JsonValueKind.String
      ? item.GetString() ?? fallback
      : fallback;

  private static string? StringOrNull(JsonElement value, string property) =>
    value.TryGetProperty(property, out var item) && item.ValueKind == JsonValueKind.String ? item.GetString() : null;

  private static string Currency(JsonElement value)
  {
    var currency = String(value, "currency_symbol");
    if (currency.Length != 3)
    {
      currency = String(value, "currency_name");
    }

    return currency.Length == 3 ? currency.ToUpperInvariant() : "USD";
  }
}
