using BuildingBlocks.Infrastructure.Serialization;
using Wolverine;
using Wolverine.RabbitMQ;

namespace BuildingBlocks.Infrastructure.Messaging;

public static class IntegrationEventBrokerExtensions
{
    /// <summary>
    /// Routes the integration events the host produces (<see cref="IntegrationEventBroker.Produces"/>, and only those)
    /// to RabbitMQ, and listens on the host's intake queue for the events the other product produces (ADR 0016).
    /// Requires <see cref="IntegrationEventExtensions.AddIntegrationEvents"/> first.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>Ownership: every registered event must be in exactly one of <see cref="IntegrationEventBroker.Produces"/>
    /// and <see cref="IntegrationEventBroker.Consumes"/>, and every listed <c>MessageType</c> must be registered;
    /// startup fails otherwise.</item>
    /// <item>Publishing: each produced event goes to the <see cref="IntegrationEventBroker.PublishExchange"/> topic
    /// exchange with its <c>MessageType</c> as the routing key, through the durable outbox. A produced event is no
    /// longer routed to local queues, so a module that reacts to its own product's contract event uses a module event
    /// instead. A consumed event gets no broker route: publishing it from this host never reaches the broker.</item>
    /// <item>Consuming: the <see cref="IntegrationEventBroker.IntakeQueue"/> is bound to the
    /// <see cref="IntegrationEventBroker.SubscribeExchange"/> with one binding per consumed <c>MessageType</c>, read
    /// through the durable inbox, with <see cref="IntegrationEventBroker.DeadLetterQueue"/> as its dead-letter queue. A
    /// received event reaches every module handler (each its own queue under <c>MultipleHandlerBehavior.Separated</c>).</item>
    /// <item>Events travel as <c>IntegrationJson</c>, <c>application/json</c>: Wolverine 6.68 picks the writer by
    /// content type, which is the host's <see cref="ModuleMessageSerializer"/>. Both endpoints also name it as their
    /// default serializer, in case a later Wolverine prefers the endpoint's; neither setting is the guarantee. The
    /// guard is the broker test that compares the bytes on the wire with <c>IntegrationJson</c>'s output.</item>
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

        var names = events.ToDictionary(type => type, type => IntegrationEventRegistry.MessageTypeOf(type)!);
        CheckOwners(names, broker);

        var serializer = options.DefaultSerializer as ModuleMessageSerializer
            ?? throw new InvalidOperationException($"The host's default serializer is not {nameof(ModuleMessageSerializer)}: call AddMessagingHost first.");

        options.UseRabbitMq(new Uri(connectionString))
            .AutoProvision()
            .DeclareExchange(broker.SubscribeExchange, exchange => exchange.ExchangeType = ExchangeType.Topic);

        var produced = names.Where(pair => broker.Produces.Contains(pair.Value)).Select(pair => pair.Key).ToList();
        if (produced.Count > 0)
        {
            options.Publish(rule =>
            {
                foreach (var type in produced)
                {
                    rule.Message(type);
                }

                rule.ToRabbitTopics(broker.PublishExchange, exchange => exchange.ExchangeType = ExchangeType.Topic)
                    .DefaultSerializer(serializer);
            });
        }

        options.ListenToRabbitQueue(broker.IntakeQueue, queue =>
            {
                foreach (var messageType in broker.Consumes)
                {
                    queue.BindExchange(broker.SubscribeExchange, messageType);
                }
            })
            .DeadLetterQueueing(new DeadLetterQueue(broker.DeadLetterQueue))
            .DefaultSerializer(serializer);

        return options;
    }

    /// <summary>Each registered event has one owner in ADR 0016's table, and each listed owner entry is registered.</summary>
    private static void CheckOwners(Dictionary<Type, string> names, IntegrationEventBroker broker)
    {
        foreach (var (type, name) in names)
        {
            var produced = broker.Produces.Contains(name);
            if (produced == broker.Consumes.Contains(name))
            {
                throw new InvalidOperationException(
                    $"Integration event {type.FullName} ('{name}') is in {(produced ? "both" : "neither")} of the produced and consumed "
                    + $"lists of the {broker.PublishExchange} broker. Each event has one producer (ADR 0016): add it to IntegrationEventBroker.");
            }
        }

        if (broker.Produces.Concat(broker.Consumes).FirstOrDefault(name => !names.ContainsValue(name)) is { } unregistered)
        {
            throw new InvalidOperationException(
                $"The {broker.PublishExchange} broker lists '{unregistered}', which is not a registered integration event.");
        }
    }
}
