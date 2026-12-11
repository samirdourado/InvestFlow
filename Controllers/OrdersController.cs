using InvestFlow.Dtos;
using InvestFlow.Models;
using InvestFlow.Services;
using Microsoft.AspNetCore.Mvc;

namespace InvestFlow.Controllers;

[ApiController]
[Route("orders")]
public class OrdersController : ControllerBase
{
    private readonly IOrderService _service;

    public OrdersController(IOrderService service) => _service = service;

    // POST /orders
    [HttpPost]
    public async Task<ActionResult<Order>> Create(CreateOrderRequest request)
    {
        var order = await _service.CreateAsync(request);

        if (order is null)
            return BadRequest(new { message = $"Ativo '{request.Ticker}' não encontrado." });

        // 202 Accepted: "recebi e vou processar"; o header Location aponta para GET /orders/{id}
        return AcceptedAtAction(nameof(GetById), new { id = order.Id }, order);
    }

    // GET /orders/{id}
    [HttpGet("{id:guid}")]      // ":guid" = a rota só aceita um Guid válido
    public async Task<ActionResult<Order>> GetById(Guid id)
    {
        var order = await _service.GetByIdAsync(id);
        if (order is null) return NotFound();
        return Ok(order);
    }

    // GET /orders
    [HttpGet]
    public async Task<ActionResult<List<Order>>> GetAll() =>
        Ok(await _service.GetAllAsync());
}