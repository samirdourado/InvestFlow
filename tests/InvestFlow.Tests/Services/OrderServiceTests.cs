using InvestFlow.Data;
using InvestFlow.Dtos;
using InvestFlow.Messaging;
using InvestFlow.Models;
using InvestFlow.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace InvestFlow.Tests.Services;

// O xUnit cria uma instância NOVA desta classe para CADA teste:
// o construtor funciona como "setup" e o Dispose como "teardown"
public class OrderServiceTests : IDisposable
{
    private readonly AppDbContext _context;
    private readonly Mock<IMessagePublisher> _publisherMock = new();
    private readonly OrderService _service;

    public OrderServiceTests()
    {
        // Banco em memória com nome único: cada teste tem o seu banco, sem interferir nos outros
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _context = new AppDbContext(options);
        _context.Database.EnsureCreated();   // aplica o seed (HasData): MXRF11, HGLG11, PETR4, ITSA4

        // NullLogger: um logger que não faz nada (não queremos testar logs)
        _service = new OrderService(_context, _publisherMock.Object, NullLogger<OrderService>.Instance);
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task CreateAsync_ComTickerExistente_SalvaOrdemPendenteComPrecoDoAtivo()
    {
        // Arrange
        var request = new CreateOrderRequest("MXRF11", OrderSide.Buy, 100);

        // Act
        var order = await _service.CreateAsync(request);

        // Assert
        Assert.NotNull(order);
        Assert.Equal("MXRF11", order.Ticker);
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(9.85m, order.Price);       // preço vem do ativo, não do cliente
        Assert.Equal(985.00m, order.Total);
        Assert.Equal(1, await _context.Orders.CountAsync());   // foi salva no banco
    }

    [Fact]
    public async Task CreateAsync_ComTickerInexistente_RetornaNullENaoPublica()
    {
        // Arrange
        var request = new CreateOrderRequest("XPTO3", OrderSide.Buy, 10);

        // Act
        var order = await _service.CreateAsync(request);

        // Assert
        Assert.Null(order);
        Assert.Equal(0, await _context.Orders.CountAsync());

        // O mock registra as chamadas: aqui garantimos que NADA foi publicado
        _publisherMock.Verify(
            p => p.PublishAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OrderCreatedMessage>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task CreateAsync_ComTickerExistente_PublicaEventoOrderCreated()
    {
        // Arrange
        var request = new CreateOrderRequest("PETR4", OrderSide.Sell, 50);

        // Act
        var order = await _service.CreateAsync(request);

        // Assert: publicou UMA vez, no exchange certo, com a routing key certa e os dados da ordem
        _publisherMock.Verify(
            p => p.PublishAsync(
                Topology.Exchange,
                Topology.OrderCreated,
                It.Is<OrderCreatedMessage>(m =>
                    m.OrderId == order!.Id &&
                    m.Ticker == "PETR4" &&
                    m.Side == OrderSide.Sell &&
                    m.Quantity == 50),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CreateAsync_QuandoRabbitMqFalha_AindaRetornaOrdemSalva()
    {
        // Arrange: o mock vira um stub que simula o RabbitMQ fora do ar
        _publisherMock
            .Setup(p => p.PublishAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OrderCreatedMessage>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("RabbitMQ indisponível"));

        var request = new CreateOrderRequest("ITSA4", OrderSide.Buy, 10);

        // Act
        var order = await _service.CreateAsync(request);

        // Assert: a exceção foi tratada, a ordem existe e continua Pending
        Assert.NotNull(order);
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(1, await _context.Orders.CountAsync());
    }

    // Theory: o mesmo teste roda 3 vezes, uma para cada InlineData
    [Theory]
    [InlineData("mxrf11")]
    [InlineData(" MXRF11 ")]
    [InlineData("Mxrf11")]
    public async Task CreateAsync_NormalizaOTicker(string tickerDigitado)
    {
        // Arrange
        var request = new CreateOrderRequest(tickerDigitado, OrderSide.Buy, 10);

        // Act
        var order = await _service.CreateAsync(request);

        // Assert
        Assert.NotNull(order);
        Assert.Equal("MXRF11", order.Ticker);
    }

    [Fact]
    public async Task GetByIdAsync_ComIdInexistente_RetornoNull()
    {
        var nonExistentId = Guid.NewGuid();

        var order = await _service.GetByIdAsync(nonExistentId);

        Assert.Null(order);
    }

    [Fact]
    public async Task GetByIdAsync_ComIdExistente_RetornaOrdem()
    {
        var request = new CreateOrderRequest("MXRF11", OrderSide.Sell, 100);
        var orderCreated = await _service.CreateAsync(request);

        var orderFound = await _service.GetByIdAsync(orderCreated!.Id);

        Assert.NotNull(orderFound);
        Assert.Equal(orderCreated.Id, orderFound.Id);
        Assert.Equal("MXRF11", orderCreated.Ticker);
        Assert.Equal(OrderSide.Sell, orderFound.Side);
    }
}