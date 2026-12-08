using Microsoft.Extensions.DependencyInjection;
using Wolverine;
using Wolverine.Runtime;
using Wolverine.Tracking;

namespace BuildingBlocks.IntegrationTests.Persistence;

/// <summary>
/// Outbox and inbox of a module DbContext on real PostgreSQL. Tracked sessions wait until every message caused by
/// the action has been handled, so "never delivered" is observed, not assumed after a delay.
/// </summary>
public sealed class OutboxInboxTests(WidgetsHostFixture fixture) : IClassFixture<WidgetsHostFixture>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Committed_handler_saves_the_change_and_delivers_the_event_through_the_module_inbox()
    {
        var id = Guid.CreateVersion7();

        var session = await fixture.Host.InvokeMessageAndWaitAsync(new CreateWidget(id, "gear"));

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

        var session = await fixture.Host.TrackActivity()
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
        var first = await fixture.Host.InvokeMessageAndWaitAsync(new CreateWidget(id, "gear"));
        var delivered = Assert.Single(first.Executed.Envelopes(), e => e.Message is WidgetCreated);
        var sender = fixture.Host.Services.GetRequiredService<IWolverineRuntime>().Endpoints.GetOrBuildSendingAgent(delivered.Destination!);
        var redelivery = new Envelope(new WidgetCreated(id)) { Id = delivered.Id, Destination = delivered.Destination };

        await fixture.Host.TrackActivity()
            .DoNotAssertOnExceptionsDetected()
            .ExecuteAndWaitAsync((Func<IMessageContext, Task>)(_ => sender.EnqueueOutgoingAsync(redelivery).AsTask()));

        Assert.Equal(1, await fixture.ReceiptCountAsync(id, _ct));
        Assert.Equal("Handled", await fixture.WidgetsInboxStatusAsync(delivered.Id, _ct));
    }
}
