namespace InvestFlow.Messaging;

// Abstração: o service não sabe que existe RabbitMQ.
// Daria para trocar por Azure Service Bus ou AWS SQS sem mexer no OrderService.
public interface IMessagePublisher
{
    Task PublishAsync<T>(string exchange, string routingKey, T message, CancellationToken cancellationToken = default);
}