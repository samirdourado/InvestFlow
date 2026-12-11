using InvestFlow.Data;
using InvestFlow.Dtos;
using InvestFlow.Models;
using Microsoft.EntityFrameworkCore;

namespace InvestFlow.Services;

public class OrderService : IOrderService
{
    private readonly AppDbContext _context;

    public OrderService(AppDbContext context) => _context = context;

    public async Task<Order?> CreateAsync(CreateOrderRequest request)
    {
        var ticker = request.Ticker.Trim().ToUpperInvariant();

        // A ordem só pode ser criada para um ativo que existe
        var asset = await _context.Assets
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Ticker == ticker);

        if (asset is null) return null;

        var order = new Order
        {
            Id = Guid.CreateVersion7(),     // Guid ordenado por tempo (.NET 9+), melhor para índices
            Ticker = asset.Ticker,
            Side = request.Side!.Value,     // "!" = "garanto que não é null" (o [Required] já validou)
            Quantity = request.Quantity,
            Price = asset.Price,            // o preço vem do servidor, nunca do cliente
            Status = OrderStatus.Pending,
            CreatedAt = DateTime.UtcNow     // sempre UTC no banco
        };

        _context.Orders.Add(order);
        await _context.SaveChangesAsync();   // aqui o INSERT acontece

        // Parte 2B: publicar a mensagem OrderCreated aqui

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