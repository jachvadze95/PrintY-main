using System.Text.Json;
using BuildingBlocks.Infrastructure.Serialization;
using BuildingBlocks.IntegrationTests.Gadgets;
using BuildingBlocks.IntegrationTests.Persistence;
using Contracts;
using Contracts.PrintOrders.V1;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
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

        // Widgets handles it; the gadgets handler throws on every attempt, so its copy ends up in gadgets' table.
        var deadLetterId = await WaitForAsync(() => DeadLetterIdAsync("gadgets", eventId), "the gadgets copy was not dead-lettered");
        await WaitForAsync(() => Task.FromResult(Handled(eventId, "widgets") ? (object)true : null), "widgets did not handle the event");
        Assert.False(Handled(eventId, "gadgets"));
        Assert.Null(await DeadLetterIdAsync("widgets", eventId));
        Assert.Equal((PrintOrderRejected.MessageType, typeof(InvalidOperationException).FullName), await FailureAsync("gadgets", deadLetterId));

        // The fix ships, then an operator marks the row replayable: Wolverine moves it back to the inbox and handles it.
        ContractEventLog.Repaired[eventId] = true;
        await ExecuteAsync("UPDATE gadgets.wolverine_dead_letters SET replayable = true WHERE id = @id", deadLetterId);

        await WaitForAsync(() => Task.FromResult(Handled(eventId, "gadgets") ? (object)true : null), "the replayed event was not handled");
        Assert.Equal(1, ContractEventLog.Received.Count(entry => entry.Module == "widgets" && EventIdOf(entry.Message) == eventId));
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
        JsonSerializer.Deserialize<PrintOrderRejected>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "v1", PrintOrderRejected.MessageType + ".json")), IntegrationJson.Options)!;

    private static Guid? EventIdOf(object message) => (message as IIntegrationEvent)?.EventId;
}
