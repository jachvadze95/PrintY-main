using BuildingBlocks.Domain.Results;
using BuildingBlocks.IntegrationTests.Gadgets;
using Wolverine.Tracking;

namespace BuildingBlocks.IntegrationTests.Persistence;

/// <summary>
/// A failed <see cref="Result"/> is the normal rejection path (docs/standards/coding.md, rule 6), so it must undo
/// the handler's transaction like an exception does: no DbContext change committed, no message sent, no event-id claim kept.
/// </summary>
public sealed class FailedResultTests(WidgetsHostFixture fixture) : IClassFixture<WidgetsHostFixture>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Failed_result_commits_no_change_and_sends_no_published_message()
    {
        var id = Guid.CreateVersion7();

        var (session, result) = await fixture.Host.InvokeMessageAndWaitAsync<Result>(new RejectWidget(id), TrackingTimeoutMs);

        Assert.Equal(RejectWidgetHandler.Rejected, result!.Error);
        Assert.DoesNotContain(session.AllRecordsInOrder(), r => r.Message is WidgetCreated);
        Assert.False(await fixture.WidgetExistsAsync(id, _ct));
        Assert.Equal(0, await fixture.ReceiptCountAsync(id, _ct));
    }

    [Fact]
    public async Task Failed_result_rolls_back_changes_the_handler_already_saved()
    {
        var id = Guid.CreateVersion7();

        var (session, result) = await fixture.Host.InvokeMessageAndWaitAsync<Result>(new RejectWidget(id, SaveBeforeRejecting: true), TrackingTimeoutMs);

        Assert.Equal(RejectWidgetHandler.Rejected, result!.Error);
        Assert.DoesNotContain(session.AllRecordsInOrder(), r => r.Message is WidgetCreated);
        Assert.False(await fixture.WidgetExistsAsync(id, _ct));
        Assert.Equal(0, await fixture.ReceiptCountAsync(id, _ct));
    }

    [Fact]
    public async Task Failed_result_sends_no_cascaded_message()
    {
        var id = Guid.CreateVersion7();

        var (session, result) = await fixture.Host.InvokeMessageAndWaitAsync<Result>(new RejectWidgetCascading(id), TrackingTimeoutMs);

        Assert.Equal(RejectWidgetHandler.Rejected, result!.Error);
        Assert.DoesNotContain(session.AllRecordsInOrder(), r => r.Message is WidgetCreated);
        Assert.False(await fixture.WidgetExistsAsync(id, _ct));
        Assert.Equal(0, await fixture.ReceiptCountAsync(id, _ct));
    }

    [Fact]
    public async Task Failed_result_sends_no_cascaded_message_returned_before_it()
    {
        var id = Guid.CreateVersion7();

        var (session, result) = await fixture.Host.InvokeMessageAndWaitAsync<Result>(new RejectWidgetCascadingEventFirst(id), TrackingTimeoutMs);

        Assert.Equal(RejectWidgetHandler.Rejected, result!.Error);
        Assert.DoesNotContain(session.AllRecordsInOrder(), r => r.Message is WidgetCreated);
        Assert.False(await fixture.WidgetExistsAsync(id, _ct));
        Assert.Equal(0, await fixture.ReceiptCountAsync(id, _ct));
    }

    [Fact]
    public async Task Fan_out_failed_result_in_one_module_undoes_only_that_module()
    {
        var widgetId = Guid.CreateVersion7();
        var eventId = Guid.CreateVersion7();

        var rejected = await Track().PublishMessageAndWaitAsync(new WidgetAssessed(eventId, widgetId, RejectInGadgets: true));
        var gadgetsReceiptsAfterRejection = await fixture.InspectedReceiptCountAsync(widgetId, _ct);
        var gadgetsClaimsAfterRejection = await fixture.GadgetsClaimsContainingAsync(eventId, _ct);
        var widgetsReceiptsAfterRejection = await fixture.WidgetsPingReceiptCountAsync(widgetId, _ct);
        await Track().PublishMessageAndWaitAsync(new WidgetAssessed(eventId, widgetId));

        Assert.Equal(2, rejected.Executed.MessagesOf<WidgetAssessed>().Count());
        Assert.Equal(0, gadgetsReceiptsAfterRejection);
        Assert.Equal(0L, gadgetsClaimsAfterRejection);
        Assert.Equal(1, widgetsReceiptsAfterRejection);
        Assert.Equal(1, await fixture.InspectedReceiptCountAsync(widgetId, _ct));
        Assert.Equal(1L, await fixture.GadgetsClaimsContainingAsync(eventId, _ct));
        Assert.Equal(1, await fixture.WidgetsPingReceiptCountAsync(widgetId, _ct));
    }

    [Fact]
    public async Task Consumer_failed_result_releases_its_event_claim_so_a_later_valid_delivery_is_handled()
    {
        var widgetId = Guid.CreateVersion7();
        var eventId = Guid.CreateVersion7();

        var rejected = await Track().PublishMessageAndWaitAsync(new WidgetInspected(eventId, widgetId, Reject: true));
        var claimsAfterRejection = await fixture.GadgetsDeduplicationCountAsync(eventId, _ct);
        var receiptsAfterRejection = await fixture.InspectedReceiptCountAsync(widgetId, _ct);
        await Track().PublishMessageAndWaitAsync(new WidgetInspected(eventId, widgetId));

        Assert.Single(rejected.Executed.MessagesOf<WidgetInspected>());
        Assert.Equal(0L, claimsAfterRejection);
        Assert.Equal(0, receiptsAfterRejection);
        Assert.Equal(1, await fixture.InspectedReceiptCountAsync(widgetId, _ct));
        Assert.Equal(1L, await fixture.GadgetsDeduplicationCountAsync(eventId, _ct));
    }

    [Fact]
    public async Task Consumer_without_a_db_context_releases_its_event_claim_on_a_failed_result()
    {
        var eventId = Guid.CreateVersion7();

        var rejected = await Track().PublishMessageAndWaitAsync(new WidgetAudited(eventId, Reject: true));
        var claimsAfterRejection = await fixture.GadgetsDeduplicationCountAsync(eventId, _ct);
        await Track().PublishMessageAndWaitAsync(new WidgetAudited(eventId));

        Assert.Single(rejected.Executed.MessagesOf<WidgetAudited>());
        Assert.Equal(0L, claimsAfterRejection);
        Assert.Equal(1L, await fixture.GadgetsDeduplicationCountAsync(eventId, _ct));
    }

    [Fact]
    public async Task Result_returned_to_no_caller_is_never_published_as_a_message()
    {
        var rejected = await Track().PublishMessageAndWaitAsync(new WidgetAudited(Guid.CreateVersion7(), Reject: true));
        var accepted = await Track().PublishMessageAndWaitAsync(new WidgetAudited(Guid.CreateVersion7()));

        Assert.Single(rejected.Executed.MessagesOf<WidgetAudited>());
        Assert.Single(accepted.Executed.MessagesOf<WidgetAudited>());
        Assert.DoesNotContain(rejected.AllRecordsInOrder(), r => r.Message is Result);
        Assert.DoesNotContain(accepted.AllRecordsInOrder(), r => r.Message is Result);
    }

    private const int TrackingTimeoutMs = 30_000;

    private TrackedSessionConfiguration Track() => fixture.Host.TrackActivity().Timeout(WidgetsHostFixture.TrackingTimeout);
}
