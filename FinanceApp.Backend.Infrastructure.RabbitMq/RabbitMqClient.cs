using System.Text;
using System.Text.Json;
using FinanceApp.Backend.Application.Abstraction.Clients;
using FinanceApp.Backend.Application.Abstraction.Repositories;
using FinanceApp.Backend.Application.Abstraction.Services;
using FinanceApp.Backend.Application.Dtos.RabbitMQDtos;
using FinanceApp.Backend.Application.Exceptions;
using FinanceApp.Backend.Application.Hubs;
using FinanceApp.Backend.Application.TransactionApi.TransactionCommands.ImportPdf;
using FinanceApp.Backend.Application.TransactionApi.TransactionCommands.MatchTransactionsCommands;
using FinanceApp.Backend.Domain.Options;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace FinanceApp.Backend.Infrastructure.RabbitMq;

public class RabbitMqClient : IRabbitMqClient
{
  private const string PDF_RETRY_COUNT_HEADER = "x-financeapp-pdf-result-retries";
  private const string MATCH_RESULT_RETRY_COUNT_HEADER = "x-financeapp-match-result-retries";
  private const string INVESTMENT_RESULT_RETRY_COUNT_HEADER = "x-financeapp-investment-result-retries";
  private const int MAX_PDF_RESULT_RETRIES = 3;
  private const int MAX_MATCH_RESULT_RETRIES = 3;
  private const int MAX_INVESTMENT_RESULT_RETRIES = 3;
  private const int MATCH_RESULT_RETRY_DELAY_MILLISECONDS = 10000;
  private const int INVESTMENT_RESULT_RETRY_DELAY_MILLISECONDS = 10000;
  private const int PDF_RESULT_RETRY_DELAY_MILLISECONDS = 10000;
  private const int PDF_REQUEST_RETRY_DELAY_MILLISECONDS = 10000;
  private readonly ILogger<IRabbitMqClient> _logger;
  private readonly IServiceProvider _serviceProvider;
  private readonly RabbitMqSettings _settings;
  private readonly IRabbitMqConnectionManager _connectionManager;
  private readonly string _pdfResultRetryQueue;
  private readonly string _pdfRequestRetryQueue;
  private readonly string _matchResultRetryQueue;
  private readonly string _matchResultDeadLetterQueue;
  private readonly string _investmentRetryQueue;
  private readonly string _investmentDeadLetterQueue;
  private readonly string _investmentResultRetryQueue;
  private readonly string _investmentResultDeadLetterQueue;
  private readonly IAsyncPolicy _declarationRetryPolicy;
  private IChannel _channel => _connectionManager.Channel ?? throw new InvalidOperationException("Channel not initialized");

  public RabbitMqClient(
    ILogger<IRabbitMqClient> logger,
    IServiceProvider serviceProvider,
    IOptions<RabbitMqSettings> options,
    IRabbitMqConnectionManager connectionManager)
  {
    _logger = logger;
    _serviceProvider = serviceProvider;
    _settings = options.Value;
    _connectionManager = connectionManager;
    _pdfResultRetryQueue = $"{_settings.PdfResultQueue}.retry";
    _pdfRequestRetryQueue = $"{_settings.PdfRequestQueue}.retry";
    _matchResultRetryQueue = $"{_settings.ResultQueue}.retry";
    _matchResultDeadLetterQueue = $"{_settings.ResultQueue}.dead";
    _investmentRetryQueue = $"{_settings.InvestmentRequestQueue}.retry";
    _investmentDeadLetterQueue = string.IsNullOrWhiteSpace(_settings.InvestmentDeadLetterQueue)
      ? $"{_settings.InvestmentRequestQueue}.dead" : _settings.InvestmentDeadLetterQueue;
    _investmentResultRetryQueue = $"{_settings.InvestmentResultQueue}.retry";
    _investmentResultDeadLetterQueue = $"{_settings.InvestmentResultQueue}.dead";
    _connectionManager.Reconnected += ResubscribeAfterReconnectAsync;

    _declarationRetryPolicy = Policy
      .Handle<Exception>()
      .WaitAndRetryAsync(
        retryCount: 3,
        sleepDurationProvider: retryAttempt => TimeSpan.FromSeconds(Math.Min(Math.Pow(2, retryAttempt), 10)),
        onRetry: (exception, timespan, retryCount, context) =>
        {
          _logger.LogWarning(exception,
            "Failed RabbitMQ declaration operation on attempt {Attempt}/3. Retrying in {Delay} seconds...",
            retryCount, timespan.TotalSeconds);
        });
  }

  private async Task ResubscribeAfterReconnectAsync(CancellationToken cancellationToken)
  {
    _logger.LogInformation("Restoring RabbitMQ queues and consumers after reconnect");
    await DeclareQueuesAsync(cancellationToken);
    await SetupConsumersAsync(cancellationToken);
    _logger.LogInformation("RabbitMQ queues and consumers restored after reconnect");
  }

  public async Task SubscribeAllAsync(CancellationToken cancellationToken = default)
  {
    try
    {
      await _connectionManager.InitializeAsync(cancellationToken);

      if (_connectionManager.IsConnected == false)
      {
        _logger.LogError("RabbitMQ connection could not be established. Cannot subscribe to queues.");
        throw new RabbitMqException("SUBSCRIBE_ALL", "RabbitMQ connection could not be established.");
      }

      await DeclareQueuesAsync(cancellationToken);
      await SetupConsumersAsync(cancellationToken);

      _logger.LogInformation("Successfully initialized RabbitMQ subscriptions");
    }
    catch (RabbitMqException ex)
    {
      _logger.LogError(ex, "Critical failure: RabbitMQ subscription setup failed. Stopping application.");
      throw;
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "Critical failure: Unexpected error during RabbitMQ subscription setup. Stopping application.");
      throw new RabbitMqException("SUBSCRIBE_ALL", "Failed to initialize RabbitMQ subscriptions.", ex);
    }
  }

  private async Task DeclareQueuesAsync(CancellationToken cancellationToken = default)
  {
    try
    {
      await _declarationRetryPolicy.ExecuteAsync(async () =>
      {
        var requestQueueArguments = new Dictionary<string, object?>
        {
          ["x-dead-letter-exchange"] = string.Empty,
          ["x-dead-letter-routing-key"] = _settings.DeadLetterQueue
        };
        await _channel.QueueDeclareAsync(_settings.RequestQueue, durable: true, exclusive: false, autoDelete: false, arguments: requestQueueArguments);
        await _channel.QueueDeclareAsync(_settings.ResultQueue, durable: true, exclusive: false, autoDelete: false);
        await _channel.QueueDeclareAsync(_matchResultRetryQueue, durable: true, exclusive: false, autoDelete: false,
          arguments: new Dictionary<string, object?>
          {
            ["x-message-ttl"] = MATCH_RESULT_RETRY_DELAY_MILLISECONDS,
            ["x-dead-letter-exchange"] = string.Empty,
            ["x-dead-letter-routing-key"] = _settings.ResultQueue
          });
        await _channel.QueueDeclareAsync(_matchResultDeadLetterQueue, durable: true, exclusive: false, autoDelete: false);
        await _channel.QueueDeclareAsync(_settings.DeadLetterQueue, durable: true, exclusive: false, autoDelete: false);
        await _channel.QueueDeclareAsync(_settings.PdfRequestQueue, durable: true, exclusive: false, autoDelete: false,
          arguments: new Dictionary<string, object?>
          {
            ["x-dead-letter-exchange"] = string.Empty,
            ["x-dead-letter-routing-key"] = _settings.PdfDeadLetterQueue
          });
        await _channel.QueueDeclareAsync(_pdfRequestRetryQueue, durable: true, exclusive: false, autoDelete: false,
          arguments: new Dictionary<string, object?>
          {
            ["x-message-ttl"] = PDF_REQUEST_RETRY_DELAY_MILLISECONDS,
            ["x-dead-letter-exchange"] = string.Empty,
            ["x-dead-letter-routing-key"] = _settings.PdfRequestQueue
          });
        await _channel.QueueDeclareAsync(_settings.PdfResultQueue, durable: true, exclusive: false, autoDelete: false);
        await _channel.QueueDeclareAsync(_pdfResultRetryQueue, durable: true, exclusive: false, autoDelete: false,
          arguments: new Dictionary<string, object?>
          {
            ["x-message-ttl"] = PDF_RESULT_RETRY_DELAY_MILLISECONDS,
            ["x-dead-letter-exchange"] = string.Empty,
            ["x-dead-letter-routing-key"] = _settings.PdfResultQueue
          });
        await _channel.QueueDeclareAsync(_settings.PdfDeadLetterQueue, durable: true, exclusive: false, autoDelete: false);
        await _channel.QueueDeclareAsync(_settings.PurchasePlanRequestQueue, durable: true, exclusive: false, autoDelete: false);
        if (!string.IsNullOrWhiteSpace(_settings.InvestmentRequestQueue))
        {
          await _channel.QueueDeclareAsync(_settings.InvestmentRequestQueue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
              ["x-dead-letter-exchange"] = string.Empty,
              ["x-dead-letter-routing-key"] = _investmentDeadLetterQueue
            });
          await _channel.QueueDeclareAsync(_investmentRetryQueue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
              ["x-message-ttl"] = 10000,
              ["x-dead-letter-exchange"] = string.Empty,
              ["x-dead-letter-routing-key"] = _settings.InvestmentRequestQueue
            });
          await _channel.QueueDeclareAsync(_settings.InvestmentResultQueue, durable: true, exclusive: false, autoDelete: false);
          await _channel.QueueDeclareAsync(_investmentResultRetryQueue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
              ["x-message-ttl"] = INVESTMENT_RESULT_RETRY_DELAY_MILLISECONDS,
              ["x-dead-letter-exchange"] = string.Empty,
              ["x-dead-letter-routing-key"] = _settings.InvestmentResultQueue
            });
          await _channel.QueueDeclareAsync(_investmentResultDeadLetterQueue, durable: true, exclusive: false, autoDelete: false);
          await _channel.QueueDeclareAsync(_investmentDeadLetterQueue, durable: true, exclusive: false, autoDelete: false);
        }

        _logger.LogDebug("Successfully declared request, result, and dead-letter queues");
      });
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "Failed to declare queues after all retry attempts");
      throw new RabbitMqException("DECLARE_QUEUES", "Failed to declare RabbitMQ queues after all retry attempts.", ex);
    }
  }

  private async Task SetupConsumersAsync(CancellationToken cancellationToken = default)
  {
    try
    {
      await _declarationRetryPolicy.ExecuteAsync(async () =>
      {
        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, ea) => await HandleMessageAsync(ea);

        await _channel.BasicConsumeAsync(queue: _settings.ResultQueue, autoAck: false, consumer: consumer, cancellationToken: cancellationToken);

        var pdfConsumer = new AsyncEventingBasicConsumer(_channel);
        pdfConsumer.ReceivedAsync += async (_, ea) => await HandlePdfResultAsync(ea);
        await _channel.BasicConsumeAsync(queue: _settings.PdfResultQueue, autoAck: false, consumer: pdfConsumer,
          cancellationToken: cancellationToken);
        _logger.LogInformation("Successfully setup PDF result consumer for queue {QueueName}", _settings.PdfResultQueue);

        var pdfDeadLetterConsumer = new AsyncEventingBasicConsumer(_channel);
        pdfDeadLetterConsumer.ReceivedAsync += async (_, ea) => await HandlePdfDeadLetterAsync(ea);
        await _channel.BasicConsumeAsync(queue: _settings.PdfDeadLetterQueue, autoAck: false,
          consumer: pdfDeadLetterConsumer, cancellationToken: cancellationToken);

        if (!string.IsNullOrWhiteSpace(_settings.InvestmentResultQueue))
        {
          var investmentResultConsumer = new AsyncEventingBasicConsumer(_channel);
          investmentResultConsumer.ReceivedAsync += async (_, ea) => await HandleInvestmentAnalysisResultAsync(ea);
          await _channel.BasicConsumeAsync(queue: _settings.InvestmentResultQueue, autoAck: false,
            consumer: investmentResultConsumer, cancellationToken: cancellationToken);
        }

        var purchasePlanConsumer = new AsyncEventingBasicConsumer(_channel);
        purchasePlanConsumer.ReceivedAsync += async (_, ea) => await HandlePurchasePlanRequestAsync(ea);
        await _channel.BasicConsumeAsync(queue: _settings.PurchasePlanRequestQueue, autoAck: false,
          consumer: purchasePlanConsumer, cancellationToken: cancellationToken);
        _logger.LogInformation("Successfully setup purchase plan consumer for queue {QueueName}",
          _settings.PurchasePlanRequestQueue);

        _logger.LogInformation("Successfully setup consumer for result queue {QueueName}", _settings.ResultQueue);
      });
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "Failed to setup consumers after all retry attempts");
      throw new RabbitMqException("SETUP_CONSUMERS", "Failed to setup RabbitMQ consumers after all retry attempts.", ex);
    }
  }

  private async Task HandlePurchasePlanRequestAsync(BasicDeliverEventArgs ea)
  {
    PurchasePlanQueueMessageDto? message = null;
    try
    {
      message = JsonSerializer.Deserialize<PurchasePlanQueueMessageDto>(ea.Body.Span)
        ?? throw new JsonException("Purchase plan request was empty.");
      if (message.CorrelationId == Guid.Empty || string.IsNullOrWhiteSpace(message.OwnerEmail))
      {
        throw new JsonException("Purchase plan request identifiers were invalid.");
      }

      using var scope = _serviceProvider.CreateScope();
      var jobs = scope.ServiceProvider.GetRequiredService<IPurchasePlanJobStore>();
      var job = await jobs.GetAsync(message.OwnerEmail, message.CorrelationId);
      if (job?.Request is null || string.IsNullOrWhiteSpace(job.UserAccessToken))
      {
        _logger.LogWarning("Purchase plan job {CorrelationId} is missing or expired", message.CorrelationId);
        await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
        return;
      }

      await jobs.SetStatusAsync(message.OwnerEmail, message.CorrelationId, "processing");
      var aiClient = scope.ServiceProvider.GetRequiredService<IAIAnalyticsClient>();
      var result = await aiClient.GeneratePurchasePlanAsync(job.Request, job.UserAccessToken, CancellationToken.None);
      await jobs.SetStatusAsync(message.OwnerEmail, message.CorrelationId, "completed", result,
        clearSensitiveData: true);
      _logger.LogInformation("Completed purchase plan job {CorrelationId}", message.CorrelationId);
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "Failed to process purchase plan job {CorrelationId}", message?.CorrelationId);
      if (message is not null && message.CorrelationId != Guid.Empty && !string.IsNullOrWhiteSpace(message.OwnerEmail))
      {
        try
        {
          using var scope = _serviceProvider.CreateScope();
          var jobs = scope.ServiceProvider.GetRequiredService<IPurchasePlanJobStore>();
          await jobs.SetStatusAsync(message.OwnerEmail, message.CorrelationId, "failed",
            error: "Purchase planning failed. Please try again.", clearSensitiveData: true);
        }
        catch (Exception statusException)
        {
          _logger.LogError(statusException, "Could not mark purchase plan job {CorrelationId} as failed", message.CorrelationId);
        }
      }
    }

    await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
  }

  private async Task HandleInvestmentAnalysisResultAsync(BasicDeliverEventArgs ea)
  {
    try
    {
      using var document = JsonDocument.Parse(ea.Body);
      var root = document.RootElement;
      var analysisId = Guid.Parse(root.GetProperty("analysis_id").GetString() ?? string.Empty);
      var correlationId = Guid.Parse(root.GetProperty("correlation_id").GetString() ?? string.Empty);
      var userEmail = root.GetProperty("user_id").GetString();
      if (analysisId == Guid.Empty || correlationId == Guid.Empty || string.IsNullOrWhiteSpace(userEmail))
      {
        throw new JsonException("Investment analysis result identifiers are invalid.");
      }

      using var scope = _serviceProvider.CreateScope();
      var analyses = scope.ServiceProvider.GetRequiredService<IRepository<FinanceApp.Backend.Domain.Entities.InvestmentAnalysis>>();
      var users = scope.ServiceProvider.GetRequiredService<IRepository<FinanceApp.Backend.Domain.Entities.User>>();
      var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
      var analysis = await analyses.GetByIdAsync(analysisId);
      if (analysis is null || analysis.WorkflowThreadId != correlationId.ToString())
      {
        _logger.LogWarning("Ignoring unmatched investment analysis result {AnalysisId}", analysisId);
        await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
        return;
      }

      var owner = await users.GetByIdAsync(analysis.UserId, noTracking: true);
      if (owner is null || !string.Equals(owner.Email, userEmail, StringComparison.OrdinalIgnoreCase))
      {
        throw new InvalidOperationException("Investment analysis result owner does not match the stored request.");
      }

      if (analysis.Status == "Completed" || analysis.Status == "Failed")
      {
        await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
        return;
      }

      if (root.TryGetProperty("status", out var status) && status.GetString() == "Running")
      {
        analysis.MarkRunning();
        await analyses.UpdateAsync(analysis);
        await unitOfWork.SaveChangesAsync();
        await scope.ServiceProvider.GetRequiredService<ISignalRService>()
          .SendToClientGroupMethodAsync(HubConstants.UserGroup(owner.Email), HubConstants.INVESTMENT_ANALYSIS_UPDATED,
            JsonSerializer.Serialize(new { analysisId, correlationId, status = analysis.Status }));
        await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
        return;
      }

      var success = root.GetProperty("success").GetBoolean();
      if (success && root.TryGetProperty("report", out var report))
      {
        analysis.Complete(report.GetRawText(),
          root.TryGetProperty("model_configuration", out var modelConfiguration) ? modelConfiguration.GetRawText() : null,
          root.TryGetProperty("skill_versions", out var skillVersions) ? skillVersions.GetRawText() : null);
      }
      else
      {
        analysis.Fail(root.TryGetProperty("error", out var error) ? error.GetString() ?? "Analysis failed." : "Analysis failed.");
      }

      await analyses.UpdateAsync(analysis);
      await unitOfWork.SaveChangesAsync();
      var notification = JsonSerializer.Serialize(new
      {
        analysisId,
        correlationId,
        status = analysis.Status
      });
      await scope.ServiceProvider.GetRequiredService<ISignalRService>()
        .SendToClientGroupMethodAsync(HubConstants.UserGroup(owner.Email), HubConstants.INVESTMENT_ANALYSIS_UPDATED, notification);
      await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogError(ex, "Could not process investment analysis result");
      var retryCount = GetInvestmentResultRetryCount(ea.BasicProperties.Headers);
      if (retryCount < MAX_INVESTMENT_RESULT_RETRIES)
      {
        try
        {
          await PublishInvestmentResultRetryAsync(ea, retryCount + 1);
          await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
          _logger.LogWarning("Scheduled investment result retry {Retry}/{MaxRetries}",
            retryCount + 1, MAX_INVESTMENT_RESULT_RETRIES);
          return;
        }
        catch (Exception retryError) when (retryError is not OperationCanceledException)
        {
          _logger.LogError(retryError, "Could not schedule investment result retry; requeueing original delivery");
          await _channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
          return;
        }
      }

      try
      {
        var headers = CopyMessageHeaders(ea.BasicProperties.Headers);
        headers["x-financeapp-dead-letter-reason"] = $"Investment analysis result failed after {MAX_INVESTMENT_RESULT_RETRIES} retries";
        var properties = new BasicProperties { Persistent = true, Headers = headers };
        await _channel.BasicPublishAsync(string.Empty, _investmentResultDeadLetterQueue, mandatory: true, properties,
          ea.Body, CancellationToken.None);
        await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
      }
      catch (Exception deadLetterError) when (deadLetterError is not OperationCanceledException)
      {
        _logger.LogError(deadLetterError, "Could not dead-letter investment result; requeueing original delivery");
        await _channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
      }
    }
  }

  private async Task PublishInvestmentResultRetryAsync(BasicDeliverEventArgs ea, int retryCount)
  {
    var headers = CopyMessageHeaders(ea.BasicProperties.Headers);
    headers[INVESTMENT_RESULT_RETRY_COUNT_HEADER] = retryCount;
    var properties = new BasicProperties { Persistent = true, Headers = headers };
    await _channel.BasicPublishAsync(string.Empty, _investmentResultRetryQueue, mandatory: true, properties,
      ea.Body, CancellationToken.None);
  }

  private static int GetInvestmentResultRetryCount(IDictionary<string, object?>? headers)
  {
    if (headers is null || !headers.TryGetValue(INVESTMENT_RESULT_RETRY_COUNT_HEADER, out var value) || value is null)
    {
      return 0;
    }

    try
    {
      return value is byte[] bytes
        ? int.Parse(Encoding.UTF8.GetString(bytes), System.Globalization.CultureInfo.InvariantCulture)
        : Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture);
    }
    catch (FormatException) { return 0; }
    catch (InvalidCastException) { return 0; }
  }

  private async Task HandleMessageAsync(BasicDeliverEventArgs ea)
  {
    RabbitMqPayload message;
    try
    {
      var settings = new Newtonsoft.Json.JsonSerializerSettings
      {
        ContractResolver = new Newtonsoft.Json.Serialization.DefaultContractResolver
        {
          NamingStrategy = new Newtonsoft.Json.Serialization.SnakeCaseNamingStrategy()
        }
      };

      var jsonString = Encoding.UTF8.GetString(ea.Body.ToArray());
      message = Newtonsoft.Json.JsonConvert.DeserializeObject<RabbitMqPayload>(jsonString, settings)
        ?? throw new JsonException("Deserialized message is null");
    }
    catch (Newtonsoft.Json.JsonException ex)
    {
      await DeadLetterMatchResultAsync(ea, "Invalid transaction matching result payload", ex);
      return;
    }
    catch (JsonException ex)
    {
      await DeadLetterMatchResultAsync(ea, "Invalid transaction matching result payload", ex);
      return;
    }

    try
    {
      using var scope = _serviceProvider.CreateScope();
      var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
      var result = await mediator.Send(new MatchTransactionsCommand(message));
      if (!result.IsSuccess)
      {
        var reason = result.ApplicationError?.Message ?? "Transaction matching result was rejected";
        await DeadLetterMatchResultAsync(ea, reason, new InvalidOperationException(reason));
        return;
      }
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      var retryCount = GetMatchResultRetryCount(ea.BasicProperties.Headers);
      if (retryCount < MAX_MATCH_RESULT_RETRIES)
      {
        try
        {
          await PublishMatchResultRetryAsync(ea, retryCount + 1);
          await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
          _logger.LogWarning(ex,
            "Scheduled transaction matching result retry {Retry}/{MaxRetries} from {RoutingKey}",
            retryCount + 1, MAX_MATCH_RESULT_RETRIES, ea.RoutingKey);
        }
        catch (Exception retryError) when (retryError is not OperationCanceledException)
        {
          _logger.LogError(retryError,
            "Could not schedule transaction matching result retry; requeueing original delivery");
          await _channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
        }

        return;
      }

      await DeadLetterMatchResultAsync(ea,
        $"Transaction matching result failed after {MAX_MATCH_RESULT_RETRIES} retries", ex);
      return;
    }

    await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
  }

  private async Task DeadLetterMatchResultAsync(BasicDeliverEventArgs ea, string reason, Exception exception)
  {
    try
    {
      await PublishMatchResultDeadLetterAsync(ea, reason);
      await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
      _logger.LogError(exception, "Moved transaction matching result from {RoutingKey} to {DeadLetterQueue}: {Reason}",
        ea.RoutingKey, _matchResultDeadLetterQueue, reason);
    }
    catch (Exception deadLetterError) when (deadLetterError is not OperationCanceledException)
    {
      _logger.LogError(deadLetterError,
        "Could not move transaction matching result from {RoutingKey} to its dead-letter queue; requeueing original delivery",
        ea.RoutingKey);
      await _channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
    }
  }

  private async Task PublishMatchResultRetryAsync(BasicDeliverEventArgs ea, int retryCount)
  {
    var headers = CopyMessageHeaders(ea.BasicProperties.Headers);
    headers[MATCH_RESULT_RETRY_COUNT_HEADER] = retryCount;
    var properties = new BasicProperties
    {
      Persistent = true,
      Headers = headers
    };

    await _channel.BasicPublishAsync(string.Empty, _matchResultRetryQueue, mandatory: true, properties, ea.Body,
      CancellationToken.None);
  }

  private async Task PublishMatchResultDeadLetterAsync(BasicDeliverEventArgs ea, string reason)
  {
    var headers = CopyMessageHeaders(ea.BasicProperties.Headers);
    headers["x-financeapp-dead-letter-reason"] = reason;
    var properties = new BasicProperties
    {
      Persistent = true,
      Headers = headers
    };

    await _channel.BasicPublishAsync(string.Empty, _matchResultDeadLetterQueue, mandatory: true, properties, ea.Body,
      CancellationToken.None);
  }

  private static Dictionary<string, object?> CopyMessageHeaders(IDictionary<string, object?>? headers) =>
    headers is null ? new Dictionary<string, object?>() : new Dictionary<string, object?>(headers);

  private static int GetMatchResultRetryCount(IDictionary<string, object?>? headers)
  {
    if (headers is null || !headers.TryGetValue(MATCH_RESULT_RETRY_COUNT_HEADER, out var value) || value is null)
    {
      return 0;
    }

    try
    {
      return value is byte[] bytes
        ? int.Parse(Encoding.UTF8.GetString(bytes), System.Globalization.CultureInfo.InvariantCulture)
        : Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture);
    }
    catch (FormatException)
    {
      return 0;
    }
    catch (InvalidCastException)
    {
      return 0;
    }
    catch (OverflowException)
    {
      return 0;
    }
  }

  private async Task HandlePdfResultAsync(BasicDeliverEventArgs ea)
  {
    string? correlationId = null;
    string? userId = null;
    try
    {
      var result = JsonSerializer.Deserialize<PdfImportResultDto>(ea.Body.Span)
        ?? throw new JsonException("PDF result was empty.");
      correlationId = result.CorrelationId;
      userId = result.UserId;
      _logger.LogInformation("Received PDF import result for correlation {CorrelationId}", correlationId);
      using var scope = _serviceProvider.CreateScope();
      if (string.Equals(result.Status, "processing", StringComparison.OrdinalIgnoreCase))
      {
        if (!Guid.TryParse(result.UserId, out var processingUserId) || !Guid.TryParse(result.CorrelationId, out _))
        {
          throw new JsonException("PDF processing status has invalid identifiers.");
        }

        var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var user = await users.GetByIdAsync(processingUserId, noTracking: true);
        if (user is not null)
        {
          var importStatuses = scope.ServiceProvider.GetRequiredService<IPdfImportStatusStore>();
          await importStatuses.SetAsync(user.Email.ToString(), Guid.Parse(result.CorrelationId), "processing");
          var signalR = scope.ServiceProvider.GetRequiredService<ISignalRService>();
          await signalR.SendToClientGroupMethodAsync(user.Email.ToString(),
            HubConstants.TRANSACTIONS_IMPORT_PROCESSING_NOTIFICATION, result.CorrelationId);
        }

        await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
        return;
      }

      var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
      var completion = await mediator.Send(new CompletePdfImportCommand(result));
      if (completion.IsSuccess)
      {
        _logger.LogInformation("Completed PDF import result for correlation {CorrelationId}", correlationId);
      }
      else
      {
        _logger.LogWarning("PDF import result was rejected for correlation {CorrelationId}: {Reason}",
          correlationId, completion.ApplicationError?.Message);
      }
      await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "Failed to process PDF import result for correlation {CorrelationId} from {RoutingKey}",
        correlationId, ea.RoutingKey);
      var retryCount = GetPdfRetryCount(ea.BasicProperties.Headers);
      if (retryCount < MAX_PDF_RESULT_RETRIES)
      {
        try
        {
          await PublishPdfResultRetryAsync(ea, retryCount + 1);
          await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
          _logger.LogWarning("Scheduled PDF result retry {Retry}/{MaxRetries} for correlation {CorrelationId}",
            retryCount + 1, MAX_PDF_RESULT_RETRIES, correlationId);
          return;
        }
        catch (Exception retryError) when (retryError is not OperationCanceledException)
        {
          _logger.LogError(retryError,
            "Could not schedule retry for PDF import result {CorrelationId}; returning it to the result queue",
            correlationId);
          await _channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
          return;
        }
      }

      if (Guid.TryParse(userId, out var failedUserId) && Guid.TryParse(correlationId, out var failedCorrelationId))
      {
        try
        {
          using var failureScope = _serviceProvider.CreateScope();
          var users = failureScope.ServiceProvider.GetRequiredService<IUserRepository>();
          var user = await users.GetByIdAsync(failedUserId, noTracking: true);
          if (user is not null)
          {
            var reason = "PDF import failed after 3 automatic retries.";
            var statuses = failureScope.ServiceProvider.GetRequiredService<IPdfImportStatusStore>();
            await statuses.SetAsync(user.Email.ToString(), failedCorrelationId, "failed", reason);
            var signalR = failureScope.ServiceProvider.GetRequiredService<ISignalRService>();
            await signalR.SendToClientGroupMethodAsync(user.Email.ToString(),
              HubConstants.TRANSACTIONS_IMPORT_FAILED_NOTIFICATION,
              JsonSerializer.Serialize(new { correlationId, reason }));
          }
        }
        catch (Exception notificationError) when (notificationError is not OperationCanceledException)
        {
          _logger.LogError(notificationError, "Could not persist or notify failure for PDF import {CorrelationId}",
            correlationId);
        }
      }

      await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
  }

  private async Task PublishPdfResultRetryAsync(BasicDeliverEventArgs ea, int retryCount)
  {
    var properties = new BasicProperties
    {
      Persistent = true,
      Expiration = PDF_RESULT_RETRY_DELAY_MILLISECONDS.ToString(System.Globalization.CultureInfo.InvariantCulture),
      Headers = new Dictionary<string, object?>
      {
        [PDF_RETRY_COUNT_HEADER] = retryCount
      }
    };

    await _channel.BasicPublishAsync(string.Empty, _pdfResultRetryQueue, mandatory: true, properties, ea.Body,
      CancellationToken.None);
  }

  private static int GetPdfRetryCount(IDictionary<string, object?>? headers)
  {
    if (headers is null || !headers.TryGetValue(PDF_RETRY_COUNT_HEADER, out var value) || value is null)
    {
      return 0;
    }

    try
    {
      return value is byte[] bytes
        ? int.Parse(Encoding.UTF8.GetString(bytes), System.Globalization.CultureInfo.InvariantCulture)
        : Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture);
    }
    catch (FormatException)
    {
      return 0;
    }
    catch (InvalidCastException)
    {
      return 0;
    }
    catch (OverflowException)
    {
      return 0;
    }
  }

  private async Task HandlePdfDeadLetterAsync(BasicDeliverEventArgs ea)
  {
    try
    {
      var job = JsonSerializer.Deserialize<PdfImportJobDto>(ea.Body.Span)
        ?? throw new JsonException("Dead-lettered PDF job was empty.");
      if (!Guid.TryParse(job.UserId, out var userId) || !Guid.TryParse(job.CorrelationId, out _))
      {
        throw new JsonException("Dead-lettered PDF job has invalid identifiers.");
      }

      using var scope = _serviceProvider.CreateScope();
      var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
      var user = await users.GetByIdAsync(userId, noTracking: true);
      if (user is not null)
      {
        var reason = "PDF import failed after 3 automatic retries.";
        var statuses = scope.ServiceProvider.GetRequiredService<IPdfImportStatusStore>();
        await statuses.SetAsync(user.Email.ToString(), Guid.Parse(job.CorrelationId), "failed", reason);
        var signalR = scope.ServiceProvider.GetRequiredService<ISignalRService>();
        var failure = JsonSerializer.Serialize(new
        {
          correlationId = job.CorrelationId,
          reason
        });
        await signalR.SendToClientGroupMethodAsync(user.Email.ToString(),
          HubConstants.TRANSACTIONS_IMPORT_FAILED_NOTIFICATION, failure);
      }
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogError(ex, "Failed to notify the user about dead-lettered PDF import");
    }
    finally
    {
      await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
  }

  public async Task PublishToQueueAsync(string queueName, string message, CancellationToken cancellationToken = default)
  {
    if (_connectionManager.IsConnected == false)
    {
      _logger.LogError("RabbitMQ connection is not established. Cannot publish message.");
      throw new RabbitMqException("PUBLISH", "RabbitMQ connection is not established.");
    }

    try
    {
      var body = Encoding.UTF8.GetBytes(message);
      var properties = new BasicProperties();
      properties.Persistent = true;

      await _channel.BasicPublishAsync(exchange: string.Empty, routingKey: queueName, mandatory: true, basicProperties: properties, body: body, cancellationToken);
      _logger.LogInformation("Message published to queue {QueueName}", queueName);
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "Failed to publish message to queue {QueueName}", queueName);
      throw new RabbitMqException("PUBLISH", $"Failed to publish message to queue {queueName}.", ex);
    }
  }
}
