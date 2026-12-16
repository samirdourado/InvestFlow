using InvestFlow.Models;

namespace InvestFlow.Messaging;

// O "contrato" da mensagem: o que o Worker vai receber.
// É separado da entidade Order de propósito: o banco pode mudar sem quebrar quem consome a mensagem.
public record OrderCreatedMessage(
    Guid OrderId,
    string Ticker,
    OrderSide Side,
    int Quantity,
    decimal Price,
    DateTime CreatedAt
);