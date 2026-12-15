using InvestFlow.Dtos;
using InvestFlow.Models;

namespace InvestFlow.Services;

public interface IOrderService
{
    Task<Order?> CreateAsync(CreateOrderRequest request);
    Task<Order?> GetByIdAsync(Guid id);
    Task<List<Order>> GetAllAsync();
}