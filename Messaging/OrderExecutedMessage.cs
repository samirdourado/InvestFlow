using InvestFlow.Models;

namespace InvestFlow.Messaging;

public record OrderExecutedMessage(
    Guid OrderId,
    string Ticker,
    OrderSide Side,
    int Quantity,
    decimal Price,
    DateTime ExecutedAt
);