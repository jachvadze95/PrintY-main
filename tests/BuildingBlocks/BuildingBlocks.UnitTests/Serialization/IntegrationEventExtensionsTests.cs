using System.Reflection;
using System.Text;
using BuildingBlocks.Infrastructure.Messaging;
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
    public void A_type_registered_again_under_another_name_fails_naming_both()
    {
        // AddIntegrationEvents reads the name from a constant, so only a direct registration can rename a type.
        var register = typeof(IntegrationEventNaming).GetMethod("Register", BindingFlags.NonPublic | BindingFlags.Static)!;
        void Register(string name) =>
            register.Invoke(null, BindingFlags.DoNotWrapExceptions, null, [new Dictionary<Type, string> { [typeof(TestRenamed)] = name }], null);
        Register(TestRenamed.MessageType);

        var error = Assert.Throws<InvalidOperationException>(() => Register("unittests.renamed.v2"));

        Assert.Contains($"already registered in this process as '{TestRenamed.MessageType}'", error.Message, StringComparison.Ordinal);
        Assert.Contains("'unittests.renamed.v2'", error.Message, StringComparison.Ordinal);
        Assert.Equal(TestRenamed.MessageType, typeof(TestRenamed).ToMessageTypeName());
    }

    [Fact]
    public void An_event_installed_before_another_host_names_it_keeps_its_MessageType()
    {
        IntegrationEventNaming.Install(typeof(TestInstalledEarly));
        _ = typeof(TestInstalledEarly).ToMessageTypeName(); // another host's handler discovery

        Host().AddIntegrationEvents([typeof(TestInstalledEarly)]);

        Assert.Equal(TestInstalledEarly.MessageType, typeof(TestInstalledEarly).ToMessageTypeName());
    }

    [Fact]
    public void An_event_another_host_named_before_it_was_registered_fails_and_points_to_Install()
    {
        // The assembly fixture has inserted the strategy already, so Wolverine caches this default name for good.
        _ = typeof(TestNamedLate).ToMessageTypeName();

        var error = Assert.Throws<InvalidOperationException>(() => Host().AddIntegrationEvents([typeof(TestNamedLate)]));

        Assert.Contains($"not '{TestNamedLate.MessageType}'", error.Message, StringComparison.Ordinal);
        Assert.Contains("IntegrationEventNaming.Install", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Installing_a_type_without_a_MessageType_constant_fails()
    {
        var error = Assert.Throws<InvalidOperationException>(() => IntegrationEventNaming.Install(typeof(TestUnnamedEvent)));

        Assert.Contains(nameof(TestUnnamedEvent), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Adding_the_broker_before_the_integration_events_fails()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Host().AddIntegrationEventBroker("amqp://localhost", IntegrationEventBroker.PrintY));

        Assert.Contains(nameof(IntegrationEventExtensions.AddIntegrationEvents), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_broker_whose_lists_give_each_registered_event_one_owner_is_accepted()
    {
        var options = Host().AddIntegrationEvents([typeof(TestOrderPlaced), typeof(TestOrderShipped)]);

        options.AddIntegrationEventBroker("amqp://localhost", Broker(produces: [TestOrderPlaced.MessageType], consumes: [TestOrderShipped.MessageType]));
    }

    [Fact]
    public void A_registered_event_in_neither_broker_list_fails()
    {
        var options = Host().AddIntegrationEvents([typeof(TestOrderPlaced), typeof(TestOrderShipped)]);

        var error = Assert.Throws<InvalidOperationException>(
            () => options.AddIntegrationEventBroker("amqp://localhost", Broker(produces: [TestOrderPlaced.MessageType], consumes: [])));

        Assert.Contains($"('{TestOrderShipped.MessageType}') is in neither", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_registered_event_in_both_broker_lists_fails()
    {
        var options = Host().AddIntegrationEvents([typeof(TestOrderPlaced)]);

        var error = Assert.Throws<InvalidOperationException>(
            () => options.AddIntegrationEventBroker("amqp://localhost", Broker(produces: [TestOrderPlaced.MessageType], consumes: [TestOrderPlaced.MessageType])));

        Assert.Contains($"('{TestOrderPlaced.MessageType}') is in both", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_broker_listing_an_unregistered_MessageType_fails()
    {
        var options = Host().AddIntegrationEvents([typeof(TestOrderPlaced)]);

        var error = Assert.Throws<InvalidOperationException>(
            () => options.AddIntegrationEventBroker("amqp://localhost", Broker(produces: [TestOrderPlaced.MessageType], consumes: ["unittests.ghost.v1"])));

        Assert.Contains("'unittests.ghost.v1'", error.Message, StringComparison.Ordinal);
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

    private static IntegrationEventBroker Broker(string[] produces, string[] consumes) =>
        new("unittests.out", "unittests.intake", "unittests.in", produces, consumes);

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

public sealed record TestInstalledEarly
{
    public const string MessageType = "unittests.installed-early.v1";
}

public sealed record TestNamedLate
{
    public const string MessageType = "unittests.named-late.v1";
}

public sealed record TestRenamed
{
    public const string MessageType = "unittests.renamed.v1";
}

public sealed record TestModuleMessage(DateTimeOffset OccurredAt);
