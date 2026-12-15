using System.Text.Json.Serialization;
using InvestFlow.Data;
using InvestFlow.Services;
using Microsoft.EntityFrameworkCore;
using InvestFlow.Messaging;

var builder = WebApplication.CreateBuilder(args);

// ===== Serviços (injeção de dependência) =====
builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
        // Enums no JSON como texto ("Buy") em vez de número (0)
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddOpenApi();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<IAssetService, AssetService>();
builder.Services.AddScoped<IOrderService, OrderService>();

// Options Pattern: liga a seção "RabbitMq" da configuração à classe RabbitMqSettings
builder.Services.Configure<RabbitMqSettings>(builder.Configuration.GetSection("RabbitMq"));

// Singleton: uma única conexão com o RabbitMQ para a aplicação inteira
builder.Services.AddSingleton<IMessagePublisher, RabbitMqPublisher>();

// Sobe o consumidor junto com a aplicação
builder.Services.AddHostedService<OrderExecutionConsumer>();
builder.Services.AddHostedService<OrderNotificationConsumer>();

var app = builder.Build();

// ===== Pipeline HTTP =====
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHttpsRedirection();
}

app.UseAuthorization();
app.MapControllers();

app.Run();