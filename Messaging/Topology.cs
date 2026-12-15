namespace InvestFlow.Messaging;

// Nomes de exchanges, routing keys e filas centralizados: evita erro de digitação espalhado pelo código
public static class Topology
{
    public const string Exchange = "investflow.orders";

    // Routing keys (os "tipos de eventos")
    public const string OrderCreated = "order.created";
    public const string OrderExecuted = "order.executed";

    // Filas (uma por consumidor)
    public const string ExecutionQueue = "orders.execution";
    public const string NotificationQueue = "orders.notifications";
}