using System.Text;
using BuildingBlocks.Infrastructure.Persistence;
using BuildingBlocks.Infrastructure.Serialization;
using Wolverine;
using Wolverine.Util;

namespace BuildingBlocks.UnitTests.Serialization;

/// <summary>
/// <see cref="IntegrationEventExtensions.AddIntegrationEvents"/>: the <c>MessageType</c> constant becomes the Wolverine
/// name, and a misdeclared event fails at configuration, not on the wire.
/// </summary>
public sealed class IntegrationEventExtensionsTests
{
    private const string ConnectionString = "Host=localhost;Database=unit";

    [Fact]
    public void A_registered_event_is_named_by_its_MessageType()
    {
        Host().AddIntegrationEvents([typeof(TestOrderPlaced)]);

        Assert.Equal(TestOrderPlaced.MessageType, typeof(TestOrderPlaced).ToMessageTypeName());
    }

    [Fact]
    public void Registering_the_same_events_on_a_second_host_is_a_no_op()
    {
        Host().AddIntegrationEvents([typeof(TestOrderShipped)]);

        var second = Host().AddIntegrationEvents([typeof(TestOrderShipped)]);

        Assert.Equal([typeof(TestOrderShipped)], second.IntegrationEventTypes());
        Assert.Equal(TestOrderShipped.MessageType, typeof(TestOrderShipped).ToMessageTypeName());
    }

    [Fact]
    public void A_type_without_a_MessageType_constant_fails()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Host().AddIntegrationEvents([typeof(TestUnnamedEvent)]));

        Assert.Contains(nameof(TestUnnamedEvent), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Two_types_with_one_MessageType_fail()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => Host().AddIntegrationEvents([typeof(TestDuplicateA), typeof(TestDuplicateB)]));

        Assert.Contains(TestDuplicateA.MessageType, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_MessageType_another_registration_in_the_process_took_fails()
    {
        Host().AddIntegrationEvents([typeof(TestTakenA)]);

        var error = Assert.Throws<InvalidOperationException>(() => Host().AddIntegrationEvents([typeof(TestTakenB)]));

        Assert.Contains(TestTakenA.MessageType, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Registering_before_the_messaging_host_fails()
    {
        Assert.Throws<InvalidOperationException>(() => new WolverineOptions().AddIntegrationEvents([typeof(TestOrderPlaced)]));
    }

    [Fact]
    public void The_host_serializer_writes_a_registered_event_with_IntegrationJson_and_other_messages_with_the_module_options()
    {
        var options = Host().AddIntegrationEvents([typeof(TestOrderPlaced)]);
        var serializer = Assert.IsType<ModuleMessageSerializer>(options.DefaultSerializer);
        var at = new DateTimeOffset(2026, 12, 8, 16, 0, 0, TimeSpan.FromHours(4));

        var integration = Encoding.UTF8.GetString(serializer.WriteMessage(new TestOrderPlaced(at)));
        var module = Encoding.UTF8.GetString(serializer.WriteMessage(new TestModuleMessage(at)));

        Assert.Equal("""{"occurredAt":"2026-12-08T12:00:00+00:00"}""", integration);
        Assert.Equal("""{"occurredAt":"2026-12-08T16:00:00+04:00"}""", module);
    }

    private static WolverineOptions Host()
    {
        var options = new WolverineOptions();
        options.AddMessagingHost(ConnectionString);
        return options;
    }
}

public sealed record TestOrderPlaced(DateTimeOffset OccurredAt)
{
    public const string MessageType = "unittests.order-placed.v1";
}

public sealed record TestOrderShipped
{
    public const string MessageType = "unittests.order-shipped.v1";
}

public sealed record TestUnnamedEvent;

public sealed record TestDuplicateA
{
    public const string MessageType = "unittests.duplicate.v1";
}

public sealed record TestDuplicateB
{
    public const string MessageType = "unittests.duplicate.v1";
}

public sealed record TestTakenA
{
    public const string MessageType = "unittests.taken.v1";
}

public sealed record TestTakenB
{
    public const string MessageType = "unittests.taken.v1";
}

public sealed record TestModuleMessage(DateTimeOffset OccurredAt);
