using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace InvestFlow.Messaging;

// Template Method: a base define o "esqueleto" (conectar, declarar, consumir, ack/nack)
// e as classes filhas preenchem só as partes que variam (fila, bindings e o tratamento)
public abstract class RabbitMqConsumerBase : BackgroundService
{
    protected static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly RabbitMqSettings _settings;
    private readonly IServiceScopeFactory _scopeFactory;
    protected readonly ILogger Logger;
    private IConnection? _connection;
    private IChannel? _channel;

    protected RabbitMqConsumerBase(
        IOptions<RabbitMqSettings> options,
        IServiceScopeFactory scopeFactory,
        ILogger logger)
    {
        _settings = options.Value;
        _scopeFactory = scopeFactory;
        Logger = logger;
    }

    // ===== O que cada consumidor precisa definir =====
    protected abstract string QueueName { get; }
    protected abstract string[] BindingKeys { get; }

    // Terminou sem exceção = sucesso (ack). Lançou exceção = falha (nack).
    protected abstract Task HandleAsync(string routingKey, string json, IServiceProvider services, CancellationToken cancellationToken);

    // ===== O esqueleto, igual para todos =====
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await StartConsumingAsync(stoppingToken);
                break;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Logger.LogWarning(ex, "[{Queue}] RabbitMQ indisponível. Nova tentativa em 5 segundos...", QueueName);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }

        try { await Task.Delay(Timeout.Infinite, stoppingToken); }
        catch (OperationCanceledException) { }
    }

    private async Task StartConsumingAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _settings.HostName,
            Port = _settings.Port,
            UserName = _settings.UserName,
            Password = _settings.Password,
            ClientProvidedName = $"investflow-{QueueName}"
        };

        _connection = await factory.CreateConnectionAsync(stoppingToken);
        _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);

        // 1. O exchange (o mesmo que o publisher declara)
        await _channel.ExchangeDeclareAsync(
            exchange: Topology.Exchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        // 2. A fila DESTE consumidor
        await _channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        // 3. Os bindings: quais routing keys chegam nesta fila
        foreach (var key in BindingKeys)
        {
            await _channel.QueueBindAsync(
                queue: QueueName,
                exchange: Topology.Exchange,
                routingKey: key,
                arguments: null,
                cancellationToken: stoppingToken);
        }

        await _channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, ea) => await HandleDeliveryAsync(ea, stoppingToken);

        await _channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Logger.LogInformation("[{Queue}] Consumidor conectado. Bindings: {Keys}", QueueName, string.Join(", ", BindingKeys));
    }

    private async Task HandleDeliveryAsync(BasicDeliverEventArgs ea, CancellationToken stoppingToken)
    {
        try
        {
            var json = Encoding.UTF8.GetString(ea.Body.Span);

            await using var scope = _scopeFactory.CreateAsyncScope();
            await HandleAsync(ea.RoutingKey, json, scope.ServiceProvider, stoppingToken);

            await _channel!.BasicAckAsync(ea.DeliveryTag, multiple: false);
        }
        catch (JsonException ex)
        {
            Logger.LogError(ex, "[{Queue}] Mensagem inválida descartada.", QueueName);
            await _channel!.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        }
        catch (OperationCanceledException)
        {
            await _channel!.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "[{Queue}] Erro ao processar. Devolvendo para a fila.", QueueName);
            await _channel!.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
    }
}