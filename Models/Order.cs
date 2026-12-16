using InvestFlow.Models;

namespace InvestFlow.Models;

public class Order
{
    public Guid Id { get; set; }
    public string Ticker { get; set; } = string.Empty;
    public OrderSide Side { get; set; }
    public int Quantity { get; set; }
    public decimal Price { get; set; }       
    public OrderStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ExecutedAt { get; set; }

    // Calculado na hora, não vira coluna no banco
    public decimal Total => Price * Quantity;
}