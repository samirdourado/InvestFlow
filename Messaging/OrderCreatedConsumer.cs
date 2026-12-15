using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using InvestFlow.Data;
using InvestFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace InvestFlow.Messaging;

// BackgroundService = tarefa que roda em segundo plano enquanto a aplicação estiver no ar
public sealed class OrderCreatedConsumer : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly RabbitMqSettings _settings;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OrderCreatedConsumer> _logger;
    private IConnection? _connection;
    private IChannel? _channel;

    public OrderCreatedConsumer(
        IOptions<RabbitMqSettings> options,
        IServiceScopeFactory scopeFactory,
        ILogger<OrderCreatedConsumer> logger)
    {
        _settings = options.Value;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Tenta conectar até conseguir: se o RabbitMQ ainda estiver subindo, a API não cai
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await StartConsumingAsync(stoppingToken);
                break;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "RabbitMQ indisponível. Nova tentativa em 5 segundos...");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }

        // Mantém o serviço vivo até a aplicação ser encerrada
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
            ClientProvidedName = "investflow-consumer"
        };

        _connection = await factory.CreateConnectionAsync(stoppingToken);
        _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);

        // Mesma declaração do publisher: quem subir primeiro cria a fila
        await _channel.QueueDeclareAsync(
            queue: _settings.OrdersQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        // Prefetch 1: o RabbitMQ só entrega a próxima mensagem depois do ack da atual
        await _channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, ea) => await HandleMessageAsync(ea, stoppingToken);

        // autoAck: false → NÓS confirmamos manualmente, só depois de processar com sucesso
        await _channel.BasicConsumeAsync(
            queue: _settings.OrdersQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        _logger.LogInformation("Consumidor conectado. Escutando a fila {Queue}", _settings.OrdersQueue);
    }

    private async Task HandleMessageAsync(BasicDeliverEventArgs ea, CancellationToken stoppingToken)
    {
        try
        {
            var json = Encoding.UTF8.GetString(ea.Body.Span);
            var message = JsonSerializer.Deserialize<OrderCreatedMessage>(json, JsonOptions)
                ?? throw new JsonException("Mensagem vazia.");

            // O BackgroundService é Singleton e o DbContext é Scoped:
            // criamos um escopo por mensagem (como se cada mensagem fosse uma "requisição")
            await using var scope = _scopeFactory.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var order = await context.Orders.FirstOrDefaultAsync(o => o.Id == message.OrderId, stoppingToken);

            if (order is null)
            {
                _logger.LogWarning("Ordem {OrderId} não encontrada. Mensagem descartada.", message.OrderId);
                await _channel!.BasicAckAsync(ea.DeliveryTag, multiple: false);
                return;
            }

            // Idempotência: se a mensagem chegar duas vezes, não executa a ordem de novo
            if (order.Status != OrderStatus.Pending)
            {
                _logger.LogInformation("Ordem {OrderId} já processada ({Status}). Ignorando.", order.Id, order.Status);
                await _channel!.BasicAckAsync(ea.DeliveryTag, multiple: false);
                return;
            }

            // Simula o envio da ordem para a bolsa
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);

            order.Status = OrderStatus.Executed;
            order.ExecutedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(stoppingToken);   // o UPDATE acontece aqui

            // Só confirma DEPOIS de salvar: se cair antes disto, a mensagem volta para a fila
            await _channel!.BasicAckAsync(ea.DeliveryTag, multiple: false);

            _logger.LogInformation("Ordem {OrderId} executada: {Side} {Quantity} {Ticker} a {Price}",
                order.Id, order.Side, order.Quantity, order.Ticker, order.Price);
        }
        catch (JsonException ex)
        {
            // Mensagem malformada: tentar de novo não resolve → descarta (requeue: false)
            _logger.LogError(ex, "Mensagem inválida descartada.");
            await _channel!.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        }
        catch (OperationCanceledException)
        {
            // A aplicação está desligando no meio do processamento: devolve para a fila
            await _channel!.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
        }
        catch (Exception ex)
        {
            // Erro temporário (ex.: banco fora do ar): devolve para a fila para tentar de novo
            _logger.LogError(ex, "Erro ao processar a mensagem. Devolvendo para a fila.");
            await _channel!.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);   // cancela o ExecuteAsync primeiro
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
    }
}