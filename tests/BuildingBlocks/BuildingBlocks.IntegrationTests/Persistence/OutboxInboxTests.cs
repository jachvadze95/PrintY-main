using BuildingBlocks.IntegrationTests.Gadgets;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;
using Wolverine.Runtime;
using Wolverine.Tracking;

namespace BuildingBlocks.IntegrationTests.Persistence;

/// <summary>
/// Outbox and inbox of module DbContexts on real PostgreSQL. Tracked sessions wait until every message caused by
/// the action has been handled, so "never delivered" and "handled once" are observed, not assumed after a delay.
/// </summary>
public sealed class OutboxInboxTests(WidgetsHostFixture fixture) : IClassFixture<WidgetsHostFixture>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Committed_handler_saves_the_change_and_delivers_the_event_through_the_module_inbox()
    {
        var id = Guid.CreateVersion7();

        var session = await Track().InvokeMessageAndWaitAsync(new CreateWidget(id, "gear"));

        var delivered = Assert.Single(session.Executed.Envelopes(), e => e.Message is WidgetCreated);
        Assert.True(await fixture.WidgetExistsAsync(id, _ct));
        Assert.Equal(1, await fixture.ReceiptCountAsync(id, _ct));
        Assert.Equal("Handled", await fixture.WidgetsInboxStatusAsync(delivered.Id, _ct));
    }

    [Fact]
    public async Task Handler_failing_after_save_and_publish_rolls_back_the_change_and_never_delivers_the_event()
    {
        var id = Guid.CreateVersion7();
        Exception? failure = null;

        var session = await Track()
            .DoNotAssertOnExceptionsDetected()
            .ExecuteAndWaitAsync((Func<IMessageContext, Task>)(async bus =>
                failure = await Record.ExceptionAsync(() => bus.InvokeAsync(new CreateWidget(id, "gear", FailAfterSave: true), _ct))));

        Assert.IsType<SimulatedFailureException>(failure);
        Assert.DoesNotContain(session.AllRecordsInOrder(), r => r.Message is WidgetCreated);
        Assert.False(await fixture.WidgetExistsAsync(id, _ct));
        Assert.Equal(0, await fixture.ReceiptCountAsync(id, _ct));
    }

    [Fact]
    public async Task Duplicate_delivery_of_the_same_message_is_handled_once()
    {
        var id = Guid.CreateVersion7();
        var first = await Track().InvokeMessageAndWaitAsync(new CreateWidget(id, "gear"));
        var delivered = Assert.Single(first.Executed.Envelopes(), e => e.Message is WidgetCreated);
        var redelivery = new Envelope(delivered.Message!) { Id = delivered.Id, Destination = delivered.Destination };

        var second = await RedeliverAsync(redelivery);

        Assert.Contains(second.Received.Envelopes(), e => e.Id == redelivery.Id);
        Assert.Equal(1, await fixture.ReceiptCountAsync(id, _ct));
        Assert.Equal("Handled", await fixture.WidgetsInboxStatusAsync(delivered.Id, _ct));
    }

    [Fact]
    public async Task Event_published_by_one_module_is_handled_by_another_with_the_claim_in_the_consumer_schema()
    {
        var id = Guid.CreateVersion7();

        var session = await Track().InvokeMessageAndWaitAsync(new ShipWidget(id));

        var shipped = Assert.IsType<WidgetShipped>(Assert.Single(session.Executed.MessagesOf<WidgetShipped>()));
        Assert.True(await fixture.WidgetExistsAsync(id, _ct));
        Assert.Equal(1, await fixture.ShippedReceiptCountAsync(id, _ct));
        Assert.Equal(1L, await fixture.GadgetsDeduplicationCountAsync(shipped.EventId, _ct));
        Assert.Equal(0L, await fixture.WidgetsDeduplicationCountAsync(shipped.EventId, _ct));
    }

    [Fact]
    public async Task Duplicate_delivery_of_an_event_to_another_module_is_handled_once()
    {
        var id = Guid.CreateVersion7();
        var first = await Track().InvokeMessageAndWaitAsync(new ShipWidget(id));
        var delivered = Assert.Single(first.Executed.Envelopes(), e => e.Message is WidgetShipped);
        var redelivery = new Envelope(delivered.Message!)
        {
            Id = delivered.Id,
            Destination = delivered.Destination,
            DeduplicationId = delivered.DeduplicationId,
        };

        var second = await RedeliverAsync(redelivery);

        Assert.Contains(second.Received.Envelopes(), e => e.Id == redelivery.Id);
        Assert.Equal(1, await fixture.ShippedReceiptCountAsync(id, _ct));
    }

    [Fact]
    public async Task Same_event_in_a_new_envelope_is_handled_once_by_the_consuming_module()
    {
        var id = Guid.CreateVersion7();
        var first = await Track().InvokeMessageAndWaitAsync(new ShipWidget(id));
        var delivered = Assert.Single(first.Executed.Envelopes(), e => e.Message is WidgetShipped);
        var republished = new Envelope(delivered.Message!)
        {
            Id = Guid.CreateVersion7(),
            Destination = delivered.Destination,
            DeduplicationId = delivered.DeduplicationId,
        };

        var second = await RedeliverAsync(republished);

        Assert.Contains(second.Received.Envelopes(), e => e.Id == republished.Id);
        Assert.Equal(1, await fixture.ShippedReceiptCountAsync(id, _ct));
        Assert.Equal(1L, await fixture.GadgetsDeduplicationCountAsync(((WidgetShipped)delivered.Message!).EventId, _ct));
    }

    [Fact]
    public async Task Consumer_failure_rolls_back_its_event_claim_with_its_changes_so_the_event_is_handled_later()
    {
        var widgetId = Guid.CreateVersion7();
        var eventId = Guid.CreateVersion7();

        await Track().DoNotAssertOnExceptionsDetected()
            .PublishMessageAndWaitAsync(new WidgetShipped(eventId, widgetId, FailInConsumer: true));
        var claimsAfterFailure = await fixture.GadgetsDeduplicationCountAsync(eventId, _ct);
        var receiptsAfterFailure = await fixture.ShippedReceiptCountAsync(widgetId, _ct);
        await Track().PublishMessageAndWaitAsync(new WidgetShipped(eventId, widgetId));

        Assert.Equal(0L, claimsAfterFailure);
        Assert.Equal(0, receiptsAfterFailure);
        Assert.Equal(1, await fixture.ShippedReceiptCountAsync(widgetId, _ct));
        Assert.Equal(1L, await fixture.GadgetsDeduplicationCountAsync(eventId, _ct));
    }

    [Fact]
    public async Task Event_consumed_by_two_modules_and_published_twice_is_handled_once_by_each_module()
    {
        var widgetId = Guid.CreateVersion7();
        var eventId = Guid.CreateVersion7();

        var first = await Track().PublishMessageAndWaitAsync(new WidgetPinged(eventId, widgetId));
        var second = await Track().PublishMessageAndWaitAsync(new WidgetPinged(eventId, widgetId));

        Assert.Equal(2, first.Received.MessagesOf<WidgetPinged>().Count());
        Assert.Equal(2, second.Received.MessagesOf<WidgetPinged>().Count());
        Assert.Equal(1, await fixture.WidgetsPingReceiptCountAsync(widgetId, _ct));
        Assert.Equal(1, await fixture.GadgetsPingReceiptCountAsync(widgetId, _ct));
        Assert.Equal(1L, await fixture.WidgetsClaimsContainingAsync(eventId, _ct));
        Assert.Equal(1L, await fixture.GadgetsClaimsContainingAsync(eventId, _ct));
    }

    private TrackedSessionConfiguration Track() => fixture.Host.TrackActivity().Timeout(WidgetsHostFixture.TrackingTimeout);

    /// <summary>Hands the envelope to its durable local queue again, as a broker redelivery would.</summary>
    private Task<ITrackedSession> RedeliverAsync(Envelope envelope)
    {
        var sender = fixture.Host.Services.GetRequiredService<IWolverineRuntime>().Endpoints.GetOrBuildSendingAgent(envelope.Destination!);
        return Track()
            .DoNotAssertOnExceptionsDetected()
            .ExecuteAndWaitAsync((Func<IMessageContext, Task>)(_ => sender.EnqueueOutgoingAsync(envelope).AsTask()));
    }
}
