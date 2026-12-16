using System.Text.Json;
using InvestFlow.Models;
using Microsoft.Extensions.Options;

namespace InvestFlow.Messaging;

public sealed class OrderNotificationConsumer : RabbitMqConsumerBase
{
    public OrderNotificationConsumer(
        IOptions<RabbitMqSettings> options,
        IServiceScopeFactory scopeFactory,
        ILogger<OrderNotificationConsumer> logger)
        : base(options, scopeFactory, logger)
    {
    }

    protected override string QueueName => Topology.NotificationQueue;
    protected override string[] BindingKeys => ["order.*"];   // TODOS os eventos de ordem

    protected override Task HandleAsync(string routingKey, string json, IServiceProvider services, CancellationToken cancellationToken)
    {
        // Lê só os campos em comum entre OrderCreated e OrderExecuted
        var evt = JsonSerializer.Deserialize<OrderEventSummary>(json, JsonOptions)
            ?? throw new JsonException("Mensagem vazia.");

        var text = routingKey switch
        {
            Topology.OrderCreated  => $"Sua ordem de {evt.Side} de {evt.Quantity} {evt.Ticker} foi RECEBIDA.",
            Topology.OrderExecuted => $"Sua ordem de {evt.Side} de {evt.Quantity} {evt.Ticker} foi EXECUTADA.",
            _                      => $"Evento '{routingKey}' na ordem {evt.OrderId}."
        };

        // Num sistema real: enviar e-mail, push ou SMS
        Logger.LogInformation("[NOTIFICAÇÃO] {Text}", text);
        return Task.CompletedTask;
    }

    private record OrderEventSummary(Guid OrderId, OrderSide Ticker, string Side, int Quantity);
}