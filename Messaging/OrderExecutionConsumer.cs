using System.Text.Json;
using InvestFlow.Data;
using InvestFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace InvestFlow.Messaging;

public sealed class OrderExecutionConsumer : RabbitMqConsumerBase
{
    private readonly IMessagePublisher _publisher;

    public OrderExecutionConsumer(
        IOptions<RabbitMqSettings> options,
        IServiceScopeFactory scopeFactory,
        ILogger<OrderExecutionConsumer> logger,
        IMessagePublisher publisher)
        : base(options, scopeFactory, logger)
    {
        _publisher = publisher;
    }

    protected override string QueueName => Topology.ExecutionQueue;
    protected override string[] BindingKeys => [Topology.OrderCreated];   // só ordens novas

    protected override async Task HandleAsync(string routingKey, string json, IServiceProvider services, CancellationToken cancellationToken)
    {
        var message = JsonSerializer.Deserialize<OrderCreatedMessage>(json, JsonOptions)
            ?? throw new JsonException("Mensagem vazia.");

        var context = services.GetRequiredService<AppDbContext>();
        var order = await context.Orders.FirstOrDefaultAsync(o => o.Id == message.OrderId, cancellationToken);

        if (order is null)
        {
            Logger.LogWarning("Ordem {OrderId} não encontrada. Mensagem descartada.", message.OrderId);
            return;
        }

        if (order.Status != OrderStatus.Pending)
        {
            Logger.LogInformation("Ordem {OrderId} já processada ({Status}). Ignorando.", order.Id, order.Status);
            return;
        }

        await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);   // simula o envio à bolsa

        order.Status = OrderStatus.Executed;
        order.ExecutedAt = DateTime.UtcNow;
        await context.SaveChangesAsync(cancellationToken);

        Logger.LogInformation("Ordem {OrderId} executada: {Side} {Quantity} {Ticker} a {Price}",
            order.Id, order.Side, order.Quantity, order.Ticker, order.Price);

        // Avisa o resto do sistema: "esta ordem foi executada"
        await _publisher.PublishAsync(
            Topology.Exchange,
            Topology.OrderExecuted,
            new OrderExecutedMessage(order.Id, order.Ticker, order.Side, order.Quantity, order.Price, order.ExecutedAt.Value),
            cancellationToken);
    }
}