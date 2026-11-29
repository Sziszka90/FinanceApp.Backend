using FinanceApp.Backend.Application.Abstraction.Clients;

namespace FinanceApp.Backend.Infrastructure;

internal sealed class TestingRabbitMqClient : IRabbitMqClient
{
  public Task SubscribeAllAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

  public Task PublishToQueueAsync(string queueName, string message,
    CancellationToken cancellationToken = default) => Task.CompletedTask;
}
