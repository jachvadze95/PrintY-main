using System.Text.Json;
using System.Text.Json.Nodes;
using BuildingBlocks.Infrastructure.Messaging;
using BuildingBlocks.Infrastructure.Serialization;
using BuildingBlocks.IntegrationTests.Gadgets;
using BuildingBlocks.IntegrationTests.Persistence;
using Contracts;
using Contracts.PrintOrders.V1;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using Wolverine;
using Wolverine.Persistence.Durability;

namespace BuildingBlocks.IntegrationTests.Messaging;

/// <summary>
/// Integration events between the products over RabbitMQ (#178, ADR 0016): published through the producer's outbox to
/// its topic exchange with the <c>MessageType</c> as routing key and <c>IntegrationJson</c> as body, delivered to the
/// other product's intake queue, stored in its inbox and handled by every module handler there.
/// </summary>
public sealed class IntegrationEventBrokerTests(BrokerHostsFixture fixture) : IClassFixture<BrokerHostsFixture>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_order_PrintX_submits_reaches_PrintY_through_the_outbox_the_broker_and_the_inbox()
    {
        var message = Sample<PrintOrderSubmitted>() with { EventId = Guid.CreateVersion7() };

        await AssertDeliveredAsync(fixture.PrintX, IntegrationEventBroker.PrintX, fixture.PrintY, message, message.EventId, handlers: 1);
    }

    [Fact]
    public async Task A_job_status_PrintY_publishes_reaches_every_PrintX_module_handler_through_the_broker()
    {
        var message = Sample<PrintJobStatusChanged>() with { EventId = Guid.CreateVersion7() };

        await AssertDeliveredAsync(fixture.PrintY, IntegrationEventBroker.PrintY, fixture.PrintX, message, message.EventId, handlers: 2);
    }

    [Fact]
    public async Task Each_intake_queue_and_its_dead_letter_queue_exist_on_the_broker()
    {
        await using var connection = await ConnectAsync();
        foreach (var queue in new[] { IntegrationEventBroker.PrintX, IntegrationEventBroker.PrintY }.SelectMany(b => new[] { b.IntakeQueue, b.DeadLetterQueue }))
        {
            await using var channel = await connection.CreateChannelAsync(cancellationToken: _ct);
            var declared = await channel.QueueDeclarePassiveAsync(queue, _ct);
            Assert.Equal(queue, declared.QueueName);
        }
    }

    [Fact]
    public async Task An_event_PrintY_cannot_read_is_moved_to_its_dead_letter_queue_not_handled()
    {
        // IntegrationJson refuses a null in a non-nullable field (ADR 0018).
        var json = JsonNode.Parse(File.ReadAllText(SamplePath(PrintOrderSubmitted.MessageType)))!.AsObject();
        var eventId = Guid.CreateVersion7();
        json["eventId"] = eventId.ToString();
        json["customerSubject"] = null;
        await using var connection = await ConnectAsync();
        await using var channel = await connection.CreateChannelAsync(cancellationToken: _ct);
        var deadLetterQueue = IntegrationEventBroker.PrintY.DeadLetterQueue;
        var before = (await channel.QueueDeclarePassiveAsync(deadLetterQueue, _ct)).MessageCount;

        var properties = new BasicProperties
        {
            MessageId = Guid.CreateVersion7().ToString(),
            ContentType = "application/json",
            Type = PrintOrderSubmitted.MessageType,
            Headers = new Dictionary<string, object?> { ["message-type"] = PrintOrderSubmitted.MessageType },
        };
        await channel.BasicPublishAsync(
            IntegrationEventBroker.PrintX.PublishExchange, PrintOrderSubmitted.MessageType, mandatory: false, properties, System.Text.Encoding.UTF8.GetBytes(json.ToJsonString()), _ct);

        await WaitForAsync(
            async () => (await channel.QueueDeclarePassiveAsync(deadLetterQueue, _ct)).MessageCount > before ? (object)true : null,
            "the event was not moved to the dead-letter queue");
        Assert.DoesNotContain(ContractEventLog.Received, entry => EventIdOf(entry.Message) == eventId);
    }

    private async Task AssertDeliveredAsync(IHost producer, IntegrationEventBroker broker, IHost consumer, IIntegrationEvent message, Guid eventId, int handlers)
    {
        var messageType = MessageTypeOf(message.GetType());
        await using var connection = await ConnectAsync();
        await using var channel = await connection.CreateChannelAsync(cancellationToken: _ct);
        var tap = await channel.QueueDeclareAsync(exclusive: true, cancellationToken: _ct);
        await channel.QueueBindAsync(tap.QueueName, broker.PublishExchange, messageType, cancellationToken: _ct);

        await producer.Services.GetRequiredService<IMessageBus>().InvokeAsync(new PublishIntegrationSample(message), _ct);

        // On the wire: the routing key is the MessageType and the body is exactly IntegrationJson's output.
        var wire = await WaitForAsync(() => channel.BasicGetAsync(tap.QueueName, autoAck: true, _ct), "the event was not published to the exchange");
        Assert.Equal(messageType, wire.RoutingKey);
        Assert.Equal("application/json", wire.BasicProperties.ContentType);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(message, message.GetType(), IntegrationJson.Options), wire.Body.ToArray());

        // The consumer's module handlers got it, read from its inbox; the producer did not handle its own event.
        await WaitForAsync(
            () => Task.FromResult<object?>(ContractEventLog.Received.Count(entry => EventIdOf(entry.Message) == eventId) >= handlers ? true : null),
            $"event {eventId} did not reach {handlers} handler(s)");
        Assert.Equal(handlers, ContractEventLog.Received.Count(entry => EventIdOf(entry.Message) == eventId));
        Assert.NotEmpty(await IncomingAsync(consumer, messageType, eventId));
        Assert.Empty(await IncomingAsync(producer, messageType, eventId));
    }

    /// <summary>The incoming envelopes of an event in every message store of a host: its inbox and its modules'.</summary>
    private static async Task<IReadOnlyList<Envelope>> IncomingAsync(IHost host, string messageType, Guid eventId)
    {
        var stores = BrokerHostsFixture.Runtime(host).Stores;
        IMessageStore[] all = [stores.Main, stores.FindAncillaryStore(typeof(WidgetsDbContext)), stores.FindAncillaryStore(typeof(GadgetsDbContext))];
        var found = new List<Envelope>();
        foreach (var store in all)
        {
            found.AddRange((await store.Admin.AllIncomingAsync()).Where(envelope =>
                envelope.MessageType == messageType
                && JsonNode.Parse(envelope.Data!)?["eventId"]?.GetValue<string>() == eventId.ToString()));
        }

        return found;
    }

    private async Task<IConnection> ConnectAsync() =>
        await new ConnectionFactory { Uri = new Uri(fixture.BrokerConnectionString) }.CreateConnectionAsync(_ct);

    private async Task<T> WaitForAsync<T>(Func<Task<T?>> attempt, string failure)
        where T : class
    {
        var deadline = DateTimeOffset.UtcNow + WidgetsHostFixture.TrackingTimeout;
        while (true)
        {
            if (await attempt() is { } result)
            {
                return result;
            }

            if (DateTimeOffset.UtcNow > deadline)
            {
                Assert.Fail($"Within {WidgetsHostFixture.TrackingTimeout.TotalSeconds} s, {failure}.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), _ct);
        }
    }

    private static T Sample<T>() =>
        JsonSerializer.Deserialize<T>(File.ReadAllText(SamplePath(MessageTypeOf(typeof(T)))), IntegrationJson.Options)!;

    /// <summary>The frozen sample of a <c>MessageType</c> (ADR 0016).</summary>
    private static string SamplePath(string messageType) =>
        Path.Combine(AppContext.BaseDirectory, "Samples", messageType[(messageType.LastIndexOf('.') + 1)..], messageType + ".json");

    private static string MessageTypeOf(Type type) => (string)type.GetField("MessageType")!.GetRawConstantValue()!;

    private static Guid? EventIdOf(object message) => (message as IIntegrationEvent)?.EventId;
}
