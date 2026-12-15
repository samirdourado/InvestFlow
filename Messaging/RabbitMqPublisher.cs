using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace InvestFlow.Messaging;

public sealed class RabbitMqPublisher : IMessagePublisher, IAsyncDisposable
{
    // JSON em camelCase com enums como texto, igual à API
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly RabbitMqSettings _settings;
    private readonly SemaphoreSlim _lock = new(1, 1);   // evita abrir duas conexões ao mesmo tempo
    private IConnection? _connection;

    public RabbitMqPublisher(IOptions<RabbitMqSettings> options) => _settings = options.Value;

    public async Task PublishAsync<T>(string queue, T message, CancellationToken cancellationToken = default)
    {
        var connection = await GetConnectionAsync(cancellationToken);

        // Canal = "sessão leve" dentro da conexão. Aqui criamos um por publicação, para simplificar.
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        // Garante que a fila existe. É idempotente: se já existir com a mesma configuração, não faz nada.
        await channel.QueueDeclareAsync(
            queue: queue,
            durable: true,        // a fila sobrevive a um reinício do RabbitMQ
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message, JsonOptions));

        var properties = new BasicProperties
        {
            Persistent = true,                    // a mensagem é gravada em disco
            ContentType = "application/json",
            MessageId = Guid.NewGuid().ToString(),
            Type = typeof(T).Name                 // ex.: "OrderCreatedMessage"
        };

        // exchange vazio = default exchange, que roteia para a fila com o mesmo nome da routing key
        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: queue,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }

    // A conexão TCP é cara, então é aberta uma vez e reaproveitada
    private async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true }) return _connection;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { IsOpen: true }) return _connection;

            var factory = new ConnectionFactory
            {
                HostName = _settings.HostName,
                Port = _settings.Port,
                UserName = _settings.UserName,
                Password = _settings.Password,
                ClientProvidedName = "investflow-api"   // nome que aparece no painel do RabbitMQ
            };

            _connection = await factory.CreateConnectionAsync(cancellationToken);
            return _connection;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null) await _connection.DisposeAsync();
        _lock.Dispose();
    }
}