using System.Text;
using System.Text.Json.Nodes;
using BuildingBlocks.Infrastructure.Serialization;
using BuildingBlocks.IntegrationTests.Gadgets;
using Contracts.PrintOrders.V1;
using Wolverine;
using Wolverine.Persistence.Durability;
using Wolverine.Tracking;
using Wolverine.Transports;
using Wolverine.Util;

namespace BuildingBlocks.IntegrationTests.Persistence;

/// <summary>
/// <c>src/Contracts</c> events through Wolverine on a module host (#110): written by the outbox and read back from the
/// inbox with <see cref="IntegrationJson"/>, under their <c>MessageType</c> name, fanned out to every module handler.
/// </summary>
public sealed class IntegrationEventMessagingTests(ContractEventsHostFixture fixture) : IClassFixture<ContractEventsHostFixture>
{
    private const string SubmittedName = PrintOrderSubmitted.MessageType;
    private const string JobStatusChangedName = PrintJobStatusChanged.MessageType;

    /// <summary>The snapshots' instant, 2026-12-08T12:00:00Z, written with a +04:00 offset.</summary>
    private static readonly DateTimeOffset _instantAtPlusFour = new(2026, 12, 8, 16, 0, 0, TimeSpan.FromHours(4));

    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public static TheoryData<string> Events => [.. ContractEventsHostFixture.Events.Select(type => type.FullName!)];

    [Theory]
    [MemberData(nameof(Events))]
    public void Every_event_is_named_by_its_MessageType_and_serialized_with_IntegrationJson(string eventType)
    {
        var type = ContractEventsHostFixture.Events.Single(t => t.FullName == eventType);

        Assert.Equal(type.GetField("MessageType")!.GetRawConstantValue(), type.ToMessageTypeName());
        Assert.True(Serializer().UsesIntegrationJson(type));
    }

    /// <summary>
    /// Byte for byte, not only as JSON trees (#179 review, O2): the serializer's copy of the options writes what
    /// <see cref="IntegrationJson.Options"/> writes, including escaping and property order.
    /// </summary>
    [Theory]
    [MemberData(nameof(Events))]
    public void Every_event_is_written_exactly_as_IntegrationJson_writes_it(string eventType)
    {
        var type = ContractEventsHostFixture.Events.Single(t => t.FullName == eventType);
        var message = System.Text.Json.JsonSerializer.Deserialize(SampleJson(type.ToMessageTypeName()), type, IntegrationJson.Options)!;
        var expected = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(message, type, IntegrationJson.Options);

        Assert.Equal(expected, Serializer().WriteMessage(message));
        Assert.Equal(expected, Serializer().Write(new Envelope(message)));
    }

    [Fact]
    public void The_host_default_serializer_is_the_module_message_serializer()
    {
        Assert.IsType<ModuleMessageSerializer>(fixture.Runtime.Options.DefaultSerializer);
    }

    [Fact]
    public void A_module_message_is_still_written_with_the_module_options()
    {
        // IntegrationJson would refuse the null in a non-nullable field (ADR 0018); the module options write it.
        var json = Encoding.UTF8.GetString(Serializer().WriteMessage(new Widget(Guid.Empty, null!)));

        Assert.False(Serializer().UsesIntegrationJson(typeof(Widget)));
        Assert.Equal("""{"id":"00000000-0000-0000-0000-000000000000","name":null}""", json);
    }

    [Fact]
    public async Task The_outbox_writes_an_event_as_its_snapshot_in_UTC_under_its_MessageType()
    {
        var eventId = Guid.CreateVersion7();
        var message = Sample<PrintJobStatusChanged>(JobStatusChangedName) with { EventId = eventId, OccurredAt = _instantAtPlusFour };

        var session = await fixture.Host.TrackActivity()
            .Timeout(WidgetsHostFixture.TrackingTimeout)
            .InvokeMessageAndWaitAsync(new PublishIntegrationSample(message));

        var sent = session.Sent.Envelopes().Where(e => e.Message is PrintJobStatusChanged).ToList();
        Assert.Equal(2, sent.Count);
        foreach (var envelope in sent)
        {
            var stored = await StoredIncomingAsync(envelope.Id);
            Assert.Equal(JobStatusChangedName, stored.MessageType);
            var body = JsonNode.Parse(stored.Data)!.AsObject();
            Assert.Equal(eventId.ToString(), body["eventId"]!.GetValue<string>());
            Assert.Equal("2026-12-08T12:00:00+00:00", body["occurredAt"]!.GetValue<string>());
            var snapshot = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Snapshots", JobStatusChangedName + ".json")))!.AsObject();
            body.Remove("eventId");
            snapshot.Remove("eventId");
            Assert.True(JsonNode.DeepEquals(snapshot, body), $"Stored body {body.ToJsonString()} differs from the snapshot.");
        }
    }

    [Fact]
    public async Task A_frozen_sample_stored_in_the_inbox_is_recovered_and_handled()
    {
        var eventId = await StoreRawAsync(SubmittedName, SampleJson(SubmittedName));

        var received = await ReceivedAsync(eventId, expected: 1);

        Assert.Equal(("widgets", eventId), (received[0].Module, ((PrintOrderSubmitted)received[0].Message).EventId));
    }

    [Fact]
    public async Task A_sample_with_null_in_a_non_nullable_field_is_dead_lettered_not_handled()
    {
        var json = SampleJson(SubmittedName);
        json["customerSubject"] = null;
        var store = fixture.Runtime.Stores.FindAncillaryStore(typeof(WidgetsDbContext));
        var deadLettersBefore = (await store.Admin.FetchCountsAsync()).DeadLetter;

        var eventId = await StoreRawAsync(SubmittedName, json);

        await WaitUntilAsync(async () => (await store.Admin.FetchCountsAsync()).DeadLetter > deadLettersBefore, "the sample was not dead-lettered");
        Assert.DoesNotContain(ContractEventLog.Received, entry => EventIdOf(entry.Message) == eventId);
    }

    [Fact]
    public async Task The_nulls_sample_stored_in_the_inbox_is_handled()
    {
        var eventId = await StoreRawAsync(JobStatusChangedName, SampleJson(JobStatusChangedName, "nulls"));

        var received = await ReceivedAsync(eventId, expected: 2);

        Assert.All(received, entry => Assert.Null(((PrintJobStatusChanged)entry.Message).ProgressPercent));
    }

    /// <summary>
    /// Under <c>MultipleHandlerBehavior.Separated</c> each module's handler has its own queue; both get the event,
    /// read with IntegrationJson, which turns the +04:00 timestamp into the same instant in UTC (ADR 0018).
    /// </summary>
    [Fact]
    public async Task An_event_fans_out_to_every_module_handler_read_with_IntegrationJson()
    {
        var json = SampleJson(JobStatusChangedName);
        json["occurredAt"] = "2026-12-08T16:00:00+04:00";

        var eventId = await StoreRawAsync(JobStatusChangedName, json);

        var received = await ReceivedAsync(eventId, expected: 2);
        Assert.Equal(["gadgets", "widgets"], received.Select(entry => entry.Module).Order(StringComparer.Ordinal));
        Assert.All(received, entry =>
        {
            var occurredAt = ((PrintJobStatusChanged)entry.Message).OccurredAt;
            Assert.Equal((TimeSpan.Zero, _instantAtPlusFour.UtcDateTime), (occurredAt.Offset, occurredAt.UtcDateTime));
        });
    }

    private ModuleMessageSerializer Serializer() => (ModuleMessageSerializer)fixture.Runtime.Options.DefaultSerializer;

    private static JsonObject SampleJson(string messageType, string? variant = null)
    {
        var version = messageType[(messageType.LastIndexOf('.') + 1)..];
        var file = Path.Combine(AppContext.BaseDirectory, "Samples", version, $"{messageType}{(variant is null ? string.Empty : "." + variant)}.json");
        return JsonNode.Parse(File.ReadAllText(file))!.AsObject();
    }

    private static T Sample<T>(string messageType) =>
        System.Text.Json.JsonSerializer.Deserialize<T>(SampleJson(messageType), IntegrationJson.Options)!;

    /// <summary>
    /// Writes the raw JSON, with a new event id, as an incoming envelope for each local queue of its message type, in
    /// that queue's store, through Wolverine's inbox API, as a transport's listener would; recovery then handles it.
    /// </summary>
    private async Task<Guid> StoreRawAsync(string messageType, JsonObject json)
    {
        var eventId = Guid.CreateVersion7();
        json["eventId"] = eventId.ToString();
        var type = ContractEventsHostFixture.Events.Single(t => t.ToMessageTypeName() == messageType);
        var routable = System.Text.Json.JsonSerializer.Deserialize(SampleJson(messageType), type, IntegrationJson.Options)!;
        foreach (var destination in fixture.Runtime.RoutingFor(type).RouteForPublish(routable, null).Select(e => e.Destination!))
        {
            var store = fixture.Runtime.Stores.TryFindAncillaryStoreForMessageType(destination, messageType) ?? fixture.Runtime.Stores.Main;
            await store.Inbox.StoreIncomingAsync(new Envelope
            {
                Id = Guid.CreateVersion7(),
                MessageType = messageType,
                ContentType = EnvelopeConstants.JsonContentType,
                Data = Encoding.UTF8.GetBytes(json.ToJsonString()),
                Destination = destination,
                Status = EnvelopeStatus.Incoming,
                OwnerId = TransportConstants.AnyNode,
                DeduplicationId = eventId.ToString(),
                SentAt = DateTimeOffset.UtcNow,
            });
        }

        return eventId;
    }

    private async Task<Envelope> StoredIncomingAsync(Guid envelopeId)
    {
        IMessageStore[] stores =
        [
            fixture.Runtime.Stores.Main,
            fixture.Runtime.Stores.FindAncillaryStore(typeof(WidgetsDbContext)),
            fixture.Runtime.Stores.FindAncillaryStore(typeof(GadgetsDbContext)),
        ];
        foreach (var store in stores)
        {
            if ((await store.Admin.AllIncomingAsync()).FirstOrDefault(e => e.Id == envelopeId) is { } envelope)
            {
                return envelope;
            }
        }

        throw new InvalidOperationException($"Envelope {envelopeId} is in no message store.");
    }

    private async Task<IReadOnlyList<(string Module, object Message)>> ReceivedAsync(Guid eventId, int expected)
    {
        await WaitUntilAsync(
            () => Task.FromResult(ContractEventLog.Received.Count(entry => EventIdOf(entry.Message) == eventId) >= expected),
            $"event {eventId} did not reach {expected} handler(s)");
        return [.. ContractEventLog.Received.Where(entry => EventIdOf(entry.Message) == eventId)];
    }

    private async Task WaitUntilAsync(Func<Task<bool>> condition, string failure)
    {
        var deadline = DateTimeOffset.UtcNow + WidgetsHostFixture.TrackingTimeout;
        while (!await condition())
        {
            if (DateTimeOffset.UtcNow > deadline)
            {
                Assert.Fail($"Within {WidgetsHostFixture.TrackingTimeout.TotalSeconds} s, {failure}.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), _ct);
        }
    }

    private static Guid? EventIdOf(object message) => (message as Contracts.IIntegrationEvent)?.EventId;
}
