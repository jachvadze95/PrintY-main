using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;
using Wolverine.Runtime;
using Wolverine.Tracking;

namespace BuildingBlocks.IntegrationTests.Persistence;

/// <summary>
/// Typed IDs in Wolverine messages on the BuildingBlocks host (<c>AddMessagingHost</c>): the same JSON shape as HTTP,
/// a bare GUID string, from the one serializer the host registers.
/// </summary>
public sealed class TypedIdMessagingTests(WidgetsHostFixture fixture) : IClassFixture<WidgetsHostFixture>
{
    private const string KnownId = "0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b";

    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public void Host_serializer_writes_a_typed_id_as_a_bare_guid_string()
    {
        var message = new SprocketCreated(SprocketId.From(Guid.Parse(KnownId)), "gear");

        var json = System.Text.Encoding.UTF8.GetString(Serializer().WriteMessage(message));

        Assert.Equal($$"""{"sprocketId":"{{KnownId}}","name":"gear"}""", json);
    }

    [Fact]
    public void Host_serializer_reads_a_typed_id_from_a_bare_guid_string()
    {
        var envelope = new Envelope { Data = System.Text.Encoding.UTF8.GetBytes($$"""{"sprocketId":"{{KnownId}}","name":"gear"}""") };

        var message = Serializer().ReadFromData(typeof(SprocketCreated), envelope);

        Assert.Equal(new SprocketCreated(SprocketId.From(Guid.Parse(KnownId)), "gear"), message);
    }

    [Theory]
    [InlineData("""{"sprocketId":"00000000-0000-0000-0000-000000000000","name":"gear"}""")]
    [InlineData("""{"sprocketId":{"value":"0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b"},"name":"gear"}""")]
    public void Host_serializer_rejects_an_empty_or_wrapped_typed_id(string json)
    {
        var envelope = new Envelope { Data = System.Text.Encoding.UTF8.GetBytes(json) };

        Assert.ThrowsAny<System.Text.Json.JsonException>(() => Serializer().ReadFromData(typeof(SprocketCreated), envelope));
    }

    [Fact]
    public async Task Published_event_with_a_typed_id_is_stored_as_a_bare_guid_string_and_handled()
    {
        var id = SprocketId.New();

        var session = await fixture.Host.TrackActivity()
            .Timeout(WidgetsHostFixture.TrackingTimeout)
            .InvokeMessageAndWaitAsync(new CreateSprocket(id, "gear"));

        var delivered = Assert.Single(session.Executed.Envelopes(), e => e.Message is SprocketCreated);
        Assert.Contains(
            $$"""{"sprocketId":"{{id.Value}}","name":"gear"}""",
            await fixture.WidgetsInboxBodyAsync(delivered.Id, _ct),
            StringComparison.Ordinal);
        var children = await fixture.WithWidgetsDbAsync(db =>
            db.Sprockets.AsNoTracking().Where(s => s.ParentId == id).ToListAsync(_ct));
        Assert.Equal("gear child", Assert.Single(children).Name);
    }

    private Wolverine.Runtime.Serialization.IMessageSerializer Serializer() =>
        fixture.Host.Services.GetRequiredService<IWolverineRuntime>().Options.DefaultSerializer;
}
