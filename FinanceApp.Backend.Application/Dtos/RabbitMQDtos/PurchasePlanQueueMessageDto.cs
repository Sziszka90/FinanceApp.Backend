namespace FinanceApp.Backend.Application.Dtos.RabbitMQDtos;

public sealed record PurchasePlanQueueMessageDto(Guid CorrelationId, string OwnerEmail);
