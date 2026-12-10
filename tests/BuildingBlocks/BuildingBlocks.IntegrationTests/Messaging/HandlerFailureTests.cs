using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BuildingBlocks.Infrastructure.Messaging;
using BuildingBlocks.Infrastructure.Serialization;
using BuildingBlocks.IntegrationTests.Gadgets;
using BuildingBlocks.IntegrationTests.Persistence;
using Contracts;
using Contracts.PrintOrders.V1;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using RabbitMQ.Client;
using Wolverine;

namespace BuildingBlocks.IntegrationTests.Messaging;

/// <summary>
/// Where a failing handler's message goes (#182): an event that was read from the intake queue but whose handler keeps
/// throwing lands in the dead-letter table of that handler's module, in the consumer's database, and not in the
/// broker's dead-letter queue (that one holds messages that could not be read). The other modules still handle it,
/// and marking the row replayable runs the handler again (<c>deploy/README.md</c>, "Dead letters").
/// </summary>
public sealed class HandlerFailureTests(BrokerHostsFixture fixture) : IClassFixture<BrokerHostsFixture>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_PrintX_handler_that_keeps_failing_dead_letters_its_modules_copy_and_a_replay_handles_it()
    {
        var eventId = Guid.CreateVersion7();
        var message = Sample() with { EventId = eventId };

        await fixture.PrintY.Services.GetRequiredService<IMessageBus>().InvokeAsync(new PublishIntegrationSample(message), _ct);

        // Widgets handles it; the gadgets handler throws, so its copy ends up in gadgets' table.
        var deadLetterId = await WaitForAsync(() => DeadLetterIdAsync("gadgets", eventId), "the gadgets copy was not dead-lettered");
        await WaitForAsync(() => Task.FromResult(Handled(eventId, "widgets") ? (object)true : null), "widgets did not handle the event");
        Assert.False(Handled(eventId, "gadgets"));
        Assert.Null(await DeadLetterIdAsync("widgets", eventId));
        Assert.Equal((PrintOrderRejected.MessageType, typeof(InvalidOperationException).FullName), await FailureAsync("gadgets", deadLetterId));

        // No retry policy: the first exception dead-letters the message. A retry policy must change this and the README.
        Assert.Equal(1, ContractEventLog.Attempts[eventId]);

        // The fix ships, then an operator marks the row replayable: Wolverine moves it back to the inbox and handles it.
        ContractEventLog.Repaired[eventId] = true;
        await ExecuteAsync("UPDATE gadgets.wolverine_dead_letters SET replayable = true WHERE id = @id", deadLetterId);

        await WaitForAsync(() => Task.FromResult(Handled(eventId, "gadgets") ? (object)true : null), "the replayed event was not handled");
        Assert.Equal(2, ContractEventLog.Attempts[eventId]);

        // Exactly once for widgets: one handled envelope in its inbox and nothing still pending.
        Assert.Equal(["Handled"], await IncomingStatusesAsync("printx", "widgets", eventId));
        Assert.Equal(1, ContractEventLog.Received.Count(entry => entry.Module == "widgets" && EventIdOf(entry.Message) == eventId));
    }

    /// <summary>
    /// The broker side (deploy/README.md, "Dead letters"). Wolverine re-publishes a message it cannot read to the
    /// dead-letter queue itself, so the dead letter's routing key is the queue's name; its <c>type</c> property still
    /// holds the <c>MessageType</c>. It is moved by publishing it again to the producer's exchange with the
    /// <c>type</c> as routing key, its properties and headers (Wolverine needs <c>type</c> and
    /// <c>deduplication-id</c>), and a new <c>message_id</c>, because the inbox recorded the failed attempt under the
    /// old one; then acknowledging it. Moving it twice is harmless: the consumer module drops the second copy by its
    /// <c>deduplication-id</c>.
    /// </summary>
    [Fact]
    public async Task A_message_moved_from_the_broker_dead_letter_queue_with_its_headers_is_handled()
    {
        var eventId = Guid.CreateVersion7();
        var json = JsonNode.Parse(File.ReadAllText(SamplePath(PrintOrderSubmitted.MessageType)))!.AsObject();
        json["eventId"] = eventId.ToString();
        var customerSubject = json["customerSubject"]!.GetValue<string>();
        json["customerSubject"] = null;
        await using var connection = await new ConnectionFactory { Uri = new Uri(fixture.BrokerConnectionString) }.CreateConnectionAsync(_ct);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: _ct);

        // As Wolverine publishes it, with a null PrintY cannot read (ADR 0018).
        var properties = new BasicProperties
        {
            MessageId = Guid.CreateVersion7().ToString(),
            Type = PrintOrderSubmitted.MessageType,
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent,
            Headers = new Dictionary<string, object?> { ["deduplication-id"] = eventId.ToString() },
        };
        await channel.BasicPublishAsync(IntegrationEventBroker.PrintX.PublishExchange, PrintOrderSubmitted.MessageType, mandatory: false, properties, Encoding.UTF8.GetBytes(json.ToJsonString()), _ct);
        var deadLetter = await WaitForAsync(
            () => channel.BasicGetAsync(IntegrationEventBroker.PrintY.DeadLetterQueue, autoAck: false, _ct), "the message was not dead-lettered");

        Assert.Equal(IntegrationEventBroker.PrintY.DeadLetterQueue, deadLetter.RoutingKey);
        Assert.Equal(PrintOrderSubmitted.MessageType, deadLetter.BasicProperties.Type);

        // The fix ships (here: the body is corrected), then the operator moves the message: publish it again to the
        // producer's exchange, then acknowledge it, never reject it.
        json["customerSubject"] = customerSubject;
        var moved = new BasicProperties(deadLetter.BasicProperties) { MessageId = Guid.CreateVersion7().ToString() };
        await channel.BasicPublishAsync(
            IntegrationEventBroker.PrintX.PublishExchange, deadLetter.BasicProperties.Type!, mandatory: false, moved, Encoding.UTF8.GetBytes(json.ToJsonString()), _ct);
        await channel.BasicAckAsync(deadLetter.DeliveryTag, multiple: false, _ct);

        await WaitForAsync(() => Task.FromResult(Handled(eventId, "widgets") ? (object)true : null), "the moved message was not handled");

        // A second move of the same dead letter (new message_id, same deduplication-id) reaches the inbox but is not handled again.
        var again = new BasicProperties(deadLetter.BasicProperties) { MessageId = Guid.CreateVersion7().ToString() };
        await channel.BasicPublishAsync(
            IntegrationEventBroker.PrintX.PublishExchange, deadLetter.BasicProperties.Type!, mandatory: false, again, Encoding.UTF8.GetBytes(json.ToJsonString()), _ct);
        await WaitForAsync(
            async () => await IncomingStatusAsync("printy", "widgets", again.MessageId) == "Handled" ? (object)true : null,
            "the second move was not processed");
        Assert.Equal(1, ContractEventLog.Received.Count(entry => entry.Module == "widgets" && EventIdOf(entry.Message) == eventId));
        Assert.Equal(0u, (await channel.QueueDeclarePassiveAsync(IntegrationEventBroker.PrintY.DeadLetterQueue, _ct)).MessageCount);
    }

    private static bool Handled(Guid eventId, string module) =>
        ContractEventLog.Received.Any(entry => entry.Module == module && EventIdOf(entry.Message) == eventId);

    private async Task<object?> DeadLetterIdAsync(string schema, Guid eventId)
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand(
            $"SELECT id FROM {schema}.wolverine_dead_letters WHERE position(convert_to(@eventId, 'UTF8') in body) > 0", connection);
        command.Parameters.AddWithValue("eventId", eventId.ToString());
        return await command.ExecuteScalarAsync(_ct);
    }

    private async Task<string?> IncomingStatusAsync(string database, string schema, string envelopeId)
    {
        await using var connection = new NpgsqlConnection(fixture.DatabaseConnectionString(database));
        await connection.OpenAsync(_ct);
        await using var command = new NpgsqlCommand($"SELECT status FROM {schema}.wolverine_incoming_envelopes WHERE id = @id::uuid", connection);
        command.Parameters.AddWithValue("id", envelopeId);
        return await command.ExecuteScalarAsync(_ct) as string;
    }

    private async Task<List<string>> IncomingStatusesAsync(string database, string schema, Guid eventId)
    {
        await using var connection = new NpgsqlConnection(fixture.DatabaseConnectionString(database));
        await connection.OpenAsync(_ct);
        await using var command = new NpgsqlCommand(
            $"SELECT status FROM {schema}.wolverine_incoming_envelopes WHERE position(convert_to(@eventId, 'UTF8') in body) > 0", connection);
        command.Parameters.AddWithValue("eventId", eventId.ToString());
        var statuses = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(_ct);
        while (await reader.ReadAsync(_ct))
        {
            statuses.Add(reader.GetString(0));
        }

        return statuses;
    }

    private async Task<(string MessageType, string ExceptionType)> FailureAsync(string schema, object id)
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand($"SELECT message_type, exception_type FROM {schema}.wolverine_dead_letters WHERE id = @id", connection);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync(_ct);
        Assert.True(await reader.ReadAsync(_ct));
        return (reader.GetString(0), reader.GetString(1));
    }

    private async Task ExecuteAsync(string sql, object id)
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        Assert.Equal(1, await command.ExecuteNonQueryAsync(_ct));
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var connection = new NpgsqlConnection(fixture.DatabaseConnectionString("printx"));
        await connection.OpenAsync(_ct);
        return connection;
    }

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

    private static PrintOrderRejected Sample() =>
        JsonSerializer.Deserialize<PrintOrderRejected>(File.ReadAllText(SamplePath(PrintOrderRejected.MessageType)), IntegrationJson.Options)!;

    private static string SamplePath(string messageType) => Path.Combine(AppContext.BaseDirectory, "Samples", "v1", messageType + ".json");

    private static Guid? EventIdOf(object message) => (message as IIntegrationEvent)?.EventId;
}
