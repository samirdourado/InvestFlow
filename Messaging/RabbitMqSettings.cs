namespace InvestFlow.Messaging;

// Espelha a seção "RabbitMq" da configuração (Options Pattern)
public class RabbitMqSettings
{
    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string OrdersQueue { get; set; } = "orders";
}