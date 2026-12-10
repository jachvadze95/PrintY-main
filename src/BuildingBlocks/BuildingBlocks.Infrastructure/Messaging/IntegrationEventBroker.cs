namespace BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// A product's side of the RabbitMQ topology for integration events (ADR 0016): it publishes the events it owns to its
/// own topic exchange with the routing key <c>MessageType</c>, and consumes the other product's events from that
/// product's exchange through its own durable intake queue, which has a dead-letter queue.
/// </summary>
/// <param name="PublishExchange">The topic exchange this product publishes to, for example <c>printy.print-orders</c>.</param>
/// <param name="IntakeQueue">The durable queue this product listens on, for example <c>printy.order-intake</c>.</param>
/// <param name="SubscribeExchange">The other product's topic exchange the intake queue is bound to.</param>
/// <param name="Produces">The <c>MessageType</c>s this product produces (ADR 0016's table): the only ones it publishes.</param>
/// <param name="Consumes">The <c>MessageType</c>s the other product produces: the only ones its intake queue binds.</param>
public sealed record IntegrationEventBroker(
    string PublishExchange,
    string IntakeQueue,
    string SubscribeExchange,
    IReadOnlyList<string> Produces,
    IReadOnlyList<string> Consumes)
{
    /// <summary>The connection string name of the broker, the AppHost's <c>rabbitmq</c> resource.</summary>
    public const string ConnectionName = "rabbitmq";

    // ADR 0016's owners. Strings, not Contracts constants: BuildingBlocks does not reference Contracts. Startup fails
    // when a registered event is in neither list or in both, so a new event cannot be left without an owner.
    private static readonly string[] _printXProduces = ["printorders.submitted.v1", "printorders.cancel-requested.v1"];

    private static readonly string[] _printYProduces =
    [
        "printorders.accepted.v1",
        "printorders.rejected.v1",
        "printorders.job-status-changed.v1",
        "printorders.completed.v1",
    ];

    /// <summary>Where the broker moves an intake message that cannot be read: <c>&lt;IntakeQueue&gt;.dead-letter</c>.</summary>
    public string DeadLetterQueue => IntakeQueue + ".dead-letter";

    /// <summary>PrintX: publishes order submissions and cancel requests, takes in PrintY's order updates.</summary>
    public static IntegrationEventBroker PrintX { get; } =
        new("printx.print-orders", "printx.order-updates", "printy.print-orders", _printXProduces, _printYProduces);

    /// <summary>PrintY: publishes order and job updates, takes in PrintX's orders.</summary>
    public static IntegrationEventBroker PrintY { get; } =
        new("printy.print-orders", "printy.order-intake", "printx.print-orders", _printYProduces, _printXProduces);
}
