using System.ComponentModel.DataAnnotations;
using investflow.Models;
using InvestFlow.Models;

namespace InvestFlow.Dtos;

// O que o cliente envia no POST. Só os campos que ele pode escolher.
public record CreateOrderRequest(
    [Required, StringLength(10)] string Ticker,
    [Required] OrderSide? Side,            // "?" para o [Required] detectar se veio vazio
    [Range(1, 1_000_000)] int Quantity
);