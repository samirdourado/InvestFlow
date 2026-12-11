using InvestFlow.Data;
using InvestFlow.Dtos;
using InvestFlow.Messaging;
using InvestFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace InvestFlow.Services;

public class OrderService : IOrderService
{
    private readonly AppDbContext _context;
    private readonly IMessagePublisher _publisher;
    private readonly RabbitMqSettings _rabbitSettings;
    private readonly ILogger<OrderService> _logger;

    public OrderService(
        AppDbContext context,
        IMessagePublisher publisher,
        IOptions<RabbitMqSettings> rabbitOptions,
        ILogger<OrderService> logger)
    {
        _context = context;
        _publisher = publisher;
        _rabbitSettings = rabbitOptions.Value;
        _logger = logger;
    }

    public async Task<Order?> CreateAsync(CreateOrderRequest request)
    {
        var ticker = request.Ticker.Trim().ToUpperInvariant();

        var asset = await _context.Assets
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Ticker == ticker);

        if (asset is null) return null;

        var order = new Order
        {
            Id = Guid.CreateVersion7(),
            Ticker = asset.Ticker,
            Side = request.Side!.Value,
            Quantity = request.Quantity,
            Price = asset.Price,
            Status = OrderStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        _context.Orders.Add(order);
        await _context.SaveChangesAsync();

        var message = new OrderCreatedMessage(
            order.Id, order.Ticker, order.Side, order.Quantity, order.Price, order.CreatedAt);

        try
        {
            await _publisher.PublishAsync(_rabbitSettings.OrdersQueue, message);
            _logger.LogInformation("Ordem {OrderId} publicada na fila {Queue}", order.Id, _rabbitSettings.OrdersQueue);
        }
        catch (Exception ex)
        {
            // A ordem já está salva. Se o RabbitMQ falhar, ela fica Pending e não se perde.
            // (Em produção isso se resolve com o Outbox Pattern; veja abaixo.)
            _logger.LogError(ex, "Falha ao publicar a ordem {OrderId}", order.Id);
        }

        return order;
    }

    public Task<Order?> GetByIdAsync(Guid id) =>
        _context.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id);

    public Task<List<Order>> GetAllAsync() =>
        _context.Orders
            .AsNoTracking()
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync();
}