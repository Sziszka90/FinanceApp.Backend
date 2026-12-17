using FinanceApp.Backend.Application.Abstraction.Clients;
using StackExchange.Redis;

namespace FinanceApp.Backend.Infrastructure.Cache;

public sealed class RedisInvestmentMarketDataRateLimiter(IConnectionMultiplexer connection) : IInvestmentMarketDataRateLimiter
{
  private const string SCRIPT = """
    local now = tonumber(ARGV[1])
    local member = ARGV[2]
    redis.call('ZREMRANGEBYSCORE', KEYS[1], '-inf', now - 60000)
    local count = redis.call('ZCARD', KEYS[1])
    if count < 5 then
      redis.call('ZADD', KEYS[1], now, member)
      redis.call('PEXPIRE', KEYS[1], 120000)
      return 0
    end
    local oldest = redis.call('ZRANGE', KEYS[1], 0, 0, 'WITHSCORES')
    return math.max(1, tonumber(oldest[2]) + 60000 - now)
    """;

  public async Task WaitForSlotAsync(CancellationToken cancellationToken)
  {
    var db = connection.GetDatabase();
    while (true)
    {
      cancellationToken.ThrowIfCancellationRequested();
      var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
      var wait = (long)(await db.ScriptEvaluateAsync(SCRIPT,
        [new RedisKey("FinanceApp:MarketData:Massive:requests")],
        [now, Guid.NewGuid().ToString("N")]));
      if (wait <= 0)
      {
        return;
      }

      await Task.Delay(TimeSpan.FromMilliseconds(wait), cancellationToken);
    }
  }
}
