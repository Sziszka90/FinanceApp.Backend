using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Asp.Versioning;
using FinanceApp.Backend.Application.Abstraction.Clients;
using FinanceApp.Backend.Application.Abstraction.Repositories;
using FinanceApp.Backend.Application.Models.Investments;
using FinanceApp.Backend.Application.Services;
using FinanceApp.Backend.Domain.Entities;
using FinanceApp.Backend.Domain.Options;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Newtonsoft.Json.Linq;

namespace FinanceApp.Backend.Presentation.WebApi.Controllers.InvestmentsController;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/investments")]
[Authorize]
[ApiController]
[Produces("application/json")]
public sealed class InvestmentsController : ControllerBase
{
  private static readonly JsonSerializerOptions _queueJson = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
  private static readonly (string Symbol, string Name, string Sector, decimal BasePrice, string? Cik)[] _catalog =
  [
    ("AAPL", "Apple Inc.", "Technology", 210m, "0000320193"), ("MSFT", "Microsoft Corporation", "Technology", 420m, "0000789019"),
    ("NVDA", "NVIDIA Corporation", "Technology", 140m, "0001045810"), ("AMZN", "Amazon.com, Inc.", "Consumer Discretionary", 220m, "0001018724"),
    ("GOOGL", "Alphabet Inc.", "Communication Services", 190m, "0001652044"), ("META", "Meta Platforms, Inc.", "Communication Services", 600m, "0001326801"),
    ("TSLA", "Tesla, Inc.", "Consumer Discretionary", 340m, "0001318605"), ("SPY", "SPDR S&P 500 ETF Trust", "Benchmark", 600m, null),
    ("QQQ", "Invesco QQQ Trust", "Benchmark", 520m, null), ("XLK", "Technology Select Sector SPDR Fund", "Benchmark", 230m, null)
  ];

  private readonly IRepository<User> _users;
  private readonly IRepository<InvestmentInstrument> _instruments;
  private readonly InvestmentPriceHistoryService _priceHistory;
  private readonly IRepository<InvestmentWatchlistItem> _watchlist;
  private readonly IRepository<InvestmentAnalysis> _analyses;
  private readonly IUnitOfWork _unitOfWork;
  private readonly IRabbitMqClient _rabbit;
  private readonly IInvestmentMarketDataProvider _marketDataProvider;
  private readonly RabbitMqSettings _rabbitSettings;

  public InvestmentsController(IRepository<User> users, IRepository<InvestmentInstrument> instruments,
    InvestmentPriceHistoryService priceHistory, IRepository<InvestmentWatchlistItem> watchlist,
    IRepository<InvestmentAnalysis> analyses, IUnitOfWork unitOfWork, IRabbitMqClient rabbit,
    IOptions<RabbitMqSettings> rabbitSettings, IInvestmentMarketDataProvider marketDataProvider)
  {
    _users = users; _instruments = instruments; _priceHistory = priceHistory; _watchlist = watchlist;
    _analyses = analyses; _unitOfWork = unitOfWork; _rabbit = rabbit; _rabbitSettings = rabbitSettings.Value;
    _marketDataProvider = marketDataProvider;
  }

  [HttpGet("instruments")]
  public async Task<IActionResult> SearchInstruments([FromQuery] string? query, CancellationToken cancellationToken)
  {
    var needle = query?.Trim() ?? string.Empty;
    if (string.Equals(_marketDataProvider.Name, "Massive", StringComparison.OrdinalIgnoreCase))
    {
      if (needle.Length == 1)
      {
        return Ok(Array.Empty<object>());
      }

      if (needle.Length >= 2)
      {
        IReadOnlyList<MarketInstrumentSearchResult> providerMatches;
        try
        {
          providerMatches = await _marketDataProvider.SearchInstrumentsAsync(needle, cancellationToken);
        }
        catch (TimeoutException)
        {
          return StatusCode(StatusCodes.Status503ServiceUnavailable,
            new { message = "Market data search is busy. Please try again shortly." });
        }
        var symbols = providerMatches.Select(item => item.Symbol).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        List<InvestmentInstrument> existing = symbols.Length == 0 ? [] :
          await _instruments.GetAllAsync(item => symbols.Contains(item.Symbol), false, cancellationToken);
        var bySymbol = existing.ToDictionary(item => item.Symbol, StringComparer.OrdinalIgnoreCase);
        foreach (var match in providerMatches)
        {
          if (bySymbol.ContainsKey(match.Symbol))
          {
            continue;
          }

          var instrument = await _instruments.CreateAsync(new InvestmentInstrument(match.Symbol, match.CompanyName,
            match.Exchange, currency: match.Currency, cik: match.Cik), cancellationToken);
          bySymbol[instrument.Symbol] = instrument;
        }
        if (existing.Count != bySymbol.Count)
        {
          await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Ok(providerMatches.Where(item => bySymbol.ContainsKey(item.Symbol)).Select(item =>
        {
          var instrument = bySymbol[item.Symbol];
          return new
          {
            instrument.Id,
            instrument.Symbol,
            instrument.CompanyName,
            instrument.Exchange,
            instrument.Sector,
            instrument.Currency,
            instrument.Cik,
            dataMode = "Licensed market data"
          };
        }));
      }
    }

    await EnsureCatalogAsync(cancellationToken);
    var catalogSymbols = _catalog.Select(item => item.Symbol).ToArray();
    var matches = needle.Length == 0
      ? await _instruments.GetAllAsync(item => item.IsActive && catalogSymbols.Contains(item.Symbol), true, cancellationToken)
      : await _instruments.GetAllAsync(item => item.IsActive &&
        (item.Symbol.Contains(needle) || item.CompanyName.Contains(needle)), true, cancellationToken);
    return Ok(matches.OrderBy(item => item.Symbol).Select(item => new
    {
      item.Id,
      item.Symbol,
      item.CompanyName,
      item.Exchange,
      item.Sector,
      item.Currency,
      item.Cik,
      dataMode = _marketDataProvider.Name == "SyntheticDemo" ? "Synthetic demo" : "Licensed market data"
    }));
  }

  [HttpGet("watchlist")]
  public async Task<IActionResult> GetWatchlist(CancellationToken cancellationToken)
  {
    var user = await CurrentUserAsync(cancellationToken);
    if (user is null)
    {
      return Unauthorized();
    }

    await EnsureCatalogAsync(cancellationToken);
    var items = await _watchlist.GetAllAsync(item => item.UserId == user.Id, true, cancellationToken);
    var output = new List<object>();
    foreach (var item in items)
    {
      var instrument = await _instruments.GetByIdAsync(item.InstrumentId, true, cancellationToken);
      if (instrument is null)
      {
        continue;
      }

      var to = InvestmentPriceHistoryService.LastCompletedDate;
      var history = await _priceHistory.ReadAsync(instrument.Id, to.AddDays(-InvestmentPriceHistoryService.HISTORY_DAYS),
        to, cancellationToken);
      var recent = history.TakeLast(2).Reverse().ToArray();
      var latest = recent.FirstOrDefault();
      var changePct = recent.Length < 2 || recent[1].Close == 0 ? (decimal?)null : (latest!.Close / recent[1].Close - 1) * 100;
      output.Add(new
      {
        item.Id,
        item.InstrumentId,
        instrument.Symbol,
        instrument.CompanyName,
        instrument.Sector,
        latestPrice = latest?.Close,
        tradingDate = latest?.TradingDate,
        changePct,
        dataMode = _marketDataProvider.Name == "SyntheticDemo" ? "Synthetic demo" : "Licensed market data"
      });
    }
    return Ok(output);
  }

  [HttpPost("watchlist")]
  public async Task<IActionResult> AddToWatchlist([FromBody] WatchlistRequest request, CancellationToken cancellationToken)
  {
    var user = await CurrentUserAsync(cancellationToken);
    if (user is null)
    {
      return Unauthorized();
    }

    var symbol = InvestmentInstrument.NormalizeSymbol(request.Symbol ?? string.Empty);
    var descriptor = _catalog.FirstOrDefault(item => item.Symbol == symbol);
    if (descriptor == default && !string.Equals(_marketDataProvider.Name, "Massive", StringComparison.OrdinalIgnoreCase))
    {
      return BadRequest(new { message = "Choose a supported US stock or benchmark." });
    }

    await EnsureCatalogAsync(cancellationToken);
    var instrument = await _instruments.GetSingleOrDefaultAsync(item => item.Symbol == symbol, false, cancellationToken);
    if (instrument is null && string.Equals(_marketDataProvider.Name, "Massive", StringComparison.OrdinalIgnoreCase))
    {
      var match = (await _marketDataProvider.SearchInstrumentsAsync(symbol, cancellationToken))
        .FirstOrDefault(item => string.Equals(item.Symbol, symbol, StringComparison.OrdinalIgnoreCase));
      if (match is null)
      {
        return BadRequest(new { message = "Choose an active US stock or ETF from the search results." });
      }

      instrument = await _instruments.CreateAsync(new InvestmentInstrument(match.Symbol, match.CompanyName,
        match.Exchange, currency: match.Currency, cik: match.Cik), cancellationToken);
      await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
    if (instrument is null)
    {
      return NotFound();
    }

    await EnsureInstrumentHistoryAsync(instrument, cancellationToken);
    var benchmarkInstrument = await _instruments.GetSingleOrDefaultAsync(item => item.Symbol == "SPY", false, cancellationToken);
    if (benchmarkInstrument is not null)
    {
      await EnsureInstrumentHistoryAsync(benchmarkInstrument, cancellationToken);
    }

    if (instrument.Sector == "Technology")
    {
      var sectorInstrument = await _instruments.GetSingleOrDefaultAsync(item => item.Symbol == "XLK", false, cancellationToken);
      if (sectorInstrument is not null)
      {
        await EnsureInstrumentHistoryAsync(sectorInstrument, cancellationToken);
      }
    }
    var existing = await _watchlist.GetSingleOrDefaultAsync(item => item.UserId == user.Id && item.InstrumentId == instrument.Id,
      false, cancellationToken);
    if (existing is not null)
    {
      return Ok(new { existing.Id, instrument.Symbol });
    }

    var added = await _watchlist.CreateAsync(new InvestmentWatchlistItem(user.Id, instrument.Id), cancellationToken);
    await _unitOfWork.SaveChangesAsync(cancellationToken);
    return Ok(new { added.Id, instrument.Symbol });
  }

  [HttpDelete("watchlist/{id:guid}")]
  public async Task<IActionResult> RemoveFromWatchlist(Guid id, CancellationToken cancellationToken)
  {
    var user = await CurrentUserAsync(cancellationToken);
    if (user is null)
    {
      return Unauthorized();
    }

    var item = await _watchlist.GetSingleOrDefaultAsync(candidate => candidate.Id == id && candidate.UserId == user.Id,
      false, cancellationToken);
    if (item is null)
    {
      return NotFound();
    }

    _watchlist.Delete(item);
    await _unitOfWork.SaveChangesAsync(cancellationToken);
    return NoContent();
  }

  [HttpGet("{symbol}/prices")]
  public async Task<IActionResult> GetPrices(string symbol, [FromQuery] string period = "1Y", CancellationToken cancellationToken = default)
  {
    if (!TryPeriod(period, out var days))
    {
      return BadRequest(new { message = "Period must be 1D, 7D, 30D, 90D or 1Y." });
    }

    var instrument = await _instruments.GetSingleOrDefaultAsync(item => item.Symbol == symbol.ToUpper(), true, cancellationToken);
    if (instrument is null)
    {
      return NotFound();
    }

    var to = InvestmentPriceHistoryService.LastCompletedDate;
    var floor = to.AddDays(days == 2 ? -InvestmentPriceHistoryService.HISTORY_DAYS : 1 - days);
    var prices = await _priceHistory.ReadAsync(instrument.Id, floor, to, cancellationToken);
    if (prices.Count == 0)
    {
      var user = await CurrentUserAsync(cancellationToken);
      if (user is not null && await _watchlist.GetFirstOrDefaultAsync(item => item.UserId == user.Id &&
        item.InstrumentId == instrument.Id, true, cancellationToken) is not null)
      {
        prices = await _priceHistory.GetOrBackfillAsync(instrument, floor, to, cancellationToken);
      }
    }

    const string benchmarkSymbol = "SPY";
    var benchmark = await _instruments.GetSingleOrDefaultAsync(item => item.Symbol == benchmarkSymbol, true, cancellationToken);
    if (days == 2)
    {
      prices = prices.TakeLast(2).ToList();
    }
    var benchmarkPrices = benchmark is null || prices.Count == 0 ? [] :
      await _priceHistory.ReadAsync(benchmark.Id, prices[0].TradingDate, prices[^1].TradingDate, cancellationToken);

    return Ok(new
    {
      instrument.Symbol,
      instrument.CompanyName,
      benchmarkSymbol,
      dataMode = _marketDataProvider.Name == "SyntheticDemo" ? "Synthetic demo" : "Licensed market data",
      prices = prices
        .Select(item => new { date = item.TradingDate, item.Open, item.High, item.Low, item.Close, item.Volume }),
      benchmarkPrices = benchmarkPrices
        .Select(item => new { date = item.TradingDate, close = item.Close })
    });
  }

  [HttpPost("analyses")]
  public async Task<IActionResult> CreateAnalysis([FromBody] CreateAnalysisRequest request, CancellationToken cancellationToken)
  {
    var user = await CurrentUserAsync(cancellationToken);
    if (user is null)
    {
      return Unauthorized();
    }

    var period = request.Period ?? "30D";
    if (!TryPeriod(period, out var days))
    {
      return BadRequest(new { message = "Choose a supported analysis period." });
    }

    var symbol = InvestmentInstrument.NormalizeSymbol(request.Symbol ?? string.Empty);
    var instrument = await _instruments.GetSingleOrDefaultAsync(item => item.Symbol == symbol, true, cancellationToken);
    var benchmark = await _instruments.GetSingleOrDefaultAsync(item => item.Symbol == "SPY", true, cancellationToken);
    if (instrument is null || benchmark is null)
    {
      return NotFound(new { message = "Instrument or benchmark history is unavailable." });
    }

    var requestedEnd = InvestmentPriceHistoryService.LastCompletedDate;
    var from = requestedEnd.AddDays(days == 2 ? -InvestmentPriceHistoryService.HISTORY_DAYS : 1 - days);
    var stock = await _priceHistory.ReadAsync(instrument.Id, from, requestedEnd, cancellationToken);
    var market = await _priceHistory.ReadAsync(benchmark.Id, from, requestedEnd, cancellationToken);
    var alignedDates = stock.Select(price => price.TradingDate).Intersect(market.Select(price => price.TradingDate)).Order().ToArray();
    if (days == 2)
    {
      alignedDates = alignedDates.TakeLast(2).ToArray();
    }

    if (alignedDates.Length < 2)
    {
      return Conflict(new { message = "Not enough aligned historical prices for this analysis." });
    }

    var to = alignedDates[^1];
    from = alignedDates[0];
    var selectedDates = alignedDates.ToHashSet();
    stock = stock.Where(price => selectedDates.Contains(price.TradingDate)).ToList();
    market = market.Where(price => selectedDates.Contains(price.TradingDate)).ToList();
    var sectorSymbol = instrument.Sector == "Technology" ? "XLK" : null;
    IReadOnlyList<InstrumentDailyPrice> sectorBars = [];
    if (sectorSymbol is not null)
    {
      var sectorInstrument = await _instruments.GetSingleOrDefaultAsync(item => item.Symbol == sectorSymbol, true, cancellationToken);
      if (sectorInstrument is not null)
      {
        sectorBars = await _priceHistory.ReadAsync(sectorInstrument.Id, from, to, cancellationToken);
      }

      sectorBars = sectorBars.Where(price => selectedDates.Contains(price.TradingDate)).ToList();
    }
    var correlationId = Guid.NewGuid();
    var analysis = new InvestmentAnalysis(user.Id, instrument.Id, benchmark.Symbol, period, from, to, correlationId.ToString());
    var job = new
    {
      correlationId,
      analysisId = analysis.Id,
      userId = user.Email,
      symbol = instrument.Symbol,
      companyName = instrument.CompanyName,
      benchmarkSymbol = benchmark.Symbol,
      period,
      cutoffDate = to,
      cik = instrument.Cik,
      dataSource = _marketDataProvider.Name,
      dataFreshness = stock.Concat(market).Max(price => price.RetrievedAt),
      instrumentPrices = stock.OrderBy(price => price.TradingDate).Select(price => new { date = price.TradingDate, close = price.Close, volume = price.Volume }),
      benchmarkPrices = market.OrderBy(price => price.TradingDate).Select(price => new { date = price.TradingDate, close = price.Close, volume = price.Volume }),
      sectorSymbol,
      sectorPrices = sectorBars.OrderBy(price => price.TradingDate).Select(price => new { date = price.TradingDate, close = price.Close, volume = price.Volume })
    };
    analysis.SetInputSnapshot(JsonSerializer.Serialize(job, _queueJson));
    await _analyses.CreateAsync(analysis, cancellationToken);
    await _unitOfWork.SaveChangesAsync(cancellationToken);
    try
    {
      await _rabbit.PublishToQueueAsync(_rabbitSettings.InvestmentRequestQueue,
        JsonSerializer.Serialize(job, _queueJson), cancellationToken);
      return Accepted(new { id = analysis.Id, correlationId, status = analysis.Status });
    }
    catch
    {
      analysis.Fail("Investment analysis could not be queued. Please try again.");
      await _analyses.UpdateAsync(analysis);
      await _unitOfWork.SaveChangesAsync(cancellationToken);
      return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = "Investment analysis is temporarily unavailable." });
    }
  }

  [HttpGet("analyses")]
  public async Task<IActionResult> GetAnalyses(CancellationToken cancellationToken)
  {
    var user = await CurrentUserAsync(cancellationToken);
    if (user is null)
    {
      return Unauthorized();
    }

    var analyses = await _analyses.GetAllAsync(item => item.UserId == user.Id, true, cancellationToken);
    var output = new List<object>();
    foreach (var analysis in analyses.OrderByDescending(item => item.Created))
    {
      var instrument = await _instruments.GetByIdAsync(analysis.InstrumentId, true, cancellationToken);
      output.Add(AnalysisDto(analysis, instrument));
    }
    return Ok(output);
  }

  [HttpGet("analyses/{id:guid}")]
  public async Task<IActionResult> GetAnalysis(Guid id, CancellationToken cancellationToken)
  {
    var user = await CurrentUserAsync(cancellationToken);
    if (user is null)
    {
      return Unauthorized();
    }

    var analysis = await _analyses.GetSingleOrDefaultAsync(item => item.Id == id && item.UserId == user.Id, true, cancellationToken);
    if (analysis is null)
    {
      return NotFound();
    }

    var instrument = await _instruments.GetByIdAsync(analysis.InstrumentId, true, cancellationToken);
    return Ok(AnalysisDto(analysis, instrument));
  }

  [HttpDelete("analyses/{id:guid}")]
  public async Task<IActionResult> DeleteAnalysis(Guid id, CancellationToken cancellationToken)
  {
    var user = await CurrentUserAsync(cancellationToken);
    if (user is null)
    {
      return Unauthorized();
    }

    var analysis = await _analyses.GetSingleOrDefaultAsync(
      item => item.Id == id && item.UserId == user.Id, false, cancellationToken);
    if (analysis is null)
    {
      return NotFound();
    }

    if (analysis.Status is not ("Completed" or "Failed"))
    {
      return Conflict(new { message = "Only completed or failed analyses can be deleted." });
    }

    _analyses.Delete(analysis);
    await _unitOfWork.SaveChangesAsync(cancellationToken);
    return NoContent();
  }

  private static object AnalysisDto(InvestmentAnalysis item, InvestmentInstrument? instrument) => new
  {
    item.Id,
    item.InstrumentId,
    symbol = instrument?.Symbol,
    companyName = instrument?.CompanyName,
    item.BenchmarkSymbol,
    item.AnalysisPeriod,
    item.StartDate,
    item.EndDate,
    item.Status,
    item.Created,
    item.CompletedAt,
    item.ErrorMessage,
    report = ParseJsonToken(item.ResultJson),
    modelConfiguration = ParseJsonToken(item.ModelConfigurationJson),
    skillVersions = ParseJsonToken(item.SkillVersionsJson)
  };

  private static JToken? ParseJsonToken(string? json) => json is null ? null : JToken.Parse(json);

  private async Task<User?> CurrentUserAsync(CancellationToken token)
  {
    var email = User.FindFirstValue(ClaimTypes.NameIdentifier);
    return string.IsNullOrWhiteSpace(email) ? null : await _users.GetSingleOrDefaultAsync(user => user.Email == email, true, token);
  }

  private async Task EnsureCatalogAsync(CancellationToken token)
  {
    foreach (var entry in _catalog)
    {
      var instrument = await _instruments.GetSingleOrDefaultAsync(item => item.Symbol == entry.Symbol, false, token);
      if (instrument is null)
      {
        instrument = await _instruments.CreateAsync(new InvestmentInstrument(entry.Symbol, entry.Name, "NASDAQ/NYSE", entry.Sector, cik: entry.Cik), token);
        await _unitOfWork.SaveChangesAsync(token);
      }
    }
  }

  private async Task EnsureInstrumentHistoryAsync(InvestmentInstrument instrument, CancellationToken token)
  {
    var to = InvestmentPriceHistoryService.LastCompletedDate;
    await _priceHistory.GetOrBackfillAsync(instrument, to.AddDays(-InvestmentPriceHistoryService.HISTORY_DAYS), to, token);
  }

  private static bool TryPeriod(string? period, out int days)
  {
    days = period?.ToUpperInvariant() switch { "1D" => 2, "7D" => 7, "30D" => 30, "90D" => 90, "1Y" => 365, _ => 0 };
    return days > 0;
  }

  public sealed record WatchlistRequest(string? Symbol);
  public sealed record CreateAnalysisRequest(string? Symbol, string? Period);
}
