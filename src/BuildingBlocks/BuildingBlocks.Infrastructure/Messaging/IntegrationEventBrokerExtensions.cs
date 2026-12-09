using BuildingBlocks.Infrastructure.Serialization;
using Wolverine;
using Wolverine.RabbitMQ;

namespace BuildingBlocks.Infrastructure.Messaging;

public static class IntegrationEventBrokerExtensions
{
    /// <summary>
    /// Routes the host's integration events (<see cref="IntegrationEventExtensions.IntegrationEventTypes"/>, and only
    /// those) to RabbitMQ, and listens on the host's intake queue (ADR 0016). Requires
    /// <see cref="IntegrationEventExtensions.AddIntegrationEvents"/> first.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>Publishing: each event goes to the <see cref="IntegrationEventBroker.PublishExchange"/> topic exchange with
    /// its <c>MessageType</c> as the routing key, through the durable outbox. An event routed to the broker is no
    /// longer routed to local queues: the host handles only what its intake queue receives.</item>
    /// <item>Consuming: the <see cref="IntegrationEventBroker.IntakeQueue"/> is bound to the
    /// <see cref="IntegrationEventBroker.SubscribeExchange"/> with one binding per event's <c>MessageType</c>, read
    /// through the durable inbox, with <see cref="IntegrationEventBroker.DeadLetterQueue"/> as its dead-letter queue. A
    /// received event reaches every module handler (each its own queue under <c>MultipleHandlerBehavior.Separated</c>).</item>
    /// <item>Both endpoints use the host's <see cref="ModuleMessageSerializer"/>, so events travel as
    /// <c>IntegrationJson</c>, <c>application/json</c>.</item>
    /// <item>Nothing else is routed to the broker: no <c>PublishAllMessages</c>, no conventional routing, no routing by
    /// namespace or assembly. Module queries such as <c>FindOrganization</c> stay local.</item>
    /// <item>Exchanges, queues and bindings are declared at startup if missing (AutoProvision).</item>
    /// </list>
    /// </remarks>
    public static WolverineOptions AddIntegrationEventBroker(this WolverineOptions options, string connectionString, IntegrationEventBroker broker)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(broker);

        var events = options.IntegrationEventTypes();
        if (events.Count == 0)
        {
            throw new InvalidOperationException(
                $"Call {nameof(IntegrationEventExtensions.AddIntegrationEvents)} with the host's events before {nameof(AddIntegrationEventBroker)}.");
        }

        var serializer = options.DefaultSerializer as ModuleMessageSerializer
            ?? throw new InvalidOperationException($"The host's default serializer is not {nameof(ModuleMessageSerializer)}: call AddMessagingHost first.");

        options.UseRabbitMq(new Uri(connectionString))
            .AutoProvision()
            .DeclareExchange(broker.SubscribeExchange, exchange => exchange.ExchangeType = ExchangeType.Topic);

        options.Publish(rule =>
        {
            foreach (var type in events)
            {
                rule.Message(type);
            }

            rule.ToRabbitTopics(broker.PublishExchange, exchange => exchange.ExchangeType = ExchangeType.Topic)
                .DefaultSerializer(serializer);
        });

        options.ListenToRabbitQueue(broker.IntakeQueue, queue =>
            {
                foreach (var type in events)
                {
                    queue.BindExchange(broker.SubscribeExchange, IntegrationEventRegistry.MessageTypeOf(type));
                }
            })
            .DeadLetterQueueing(new DeadLetterQueue(broker.DeadLetterQueue))
            .DefaultSerializer(serializer);

        return options;
    }
}
