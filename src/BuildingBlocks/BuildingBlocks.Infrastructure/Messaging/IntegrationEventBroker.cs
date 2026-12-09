namespace BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// A product's side of the RabbitMQ topology for integration events (ADR 0016): it publishes to its own topic
/// exchange with the routing key <c>MessageType</c>, and consumes the other product's exchange through its own durable
/// intake queue, which has a dead-letter queue.
/// </summary>
/// <param name="PublishExchange">The topic exchange this product publishes to, for example <c>printy.print-orders</c>.</param>
/// <param name="IntakeQueue">The durable queue this product listens on, for example <c>printy.order-intake</c>.</param>
/// <param name="SubscribeExchange">The other product's topic exchange the intake queue is bound to.</param>
public sealed record IntegrationEventBroker(string PublishExchange, string IntakeQueue, string SubscribeExchange)
{
    /// <summary>The connection string name of the broker, the AppHost's <c>rabbitmq</c> resource.</summary>
    public const string ConnectionName = "rabbitmq";

    /// <summary>Where the broker moves an intake message that cannot be handled: <c>&lt;IntakeQueue&gt;.dead-letter</c>.</summary>
    public string DeadLetterQueue => IntakeQueue + ".dead-letter";

    /// <summary>PrintX: publishes order submissions and cancel requests, takes in PrintY's order updates.</summary>
    public static IntegrationEventBroker PrintX { get; } = new("printx.print-orders", "printx.order-updates", "printy.print-orders");

    /// <summary>PrintY: publishes order and job updates, takes in PrintX's orders.</summary>
    public static IntegrationEventBroker PrintY { get; } = new("printy.print-orders", "printy.order-intake", "printx.print-orders");
}
