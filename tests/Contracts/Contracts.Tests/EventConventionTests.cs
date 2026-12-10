using System.Reflection;
using System.Text.RegularExpressions;

namespace Contracts.Tests;

/// <summary>Rules every event in <c>src/Contracts</c> follows (ADR 0016).</summary>
public sealed partial class EventConventionTests
{
    public static TheoryData<string> Events => IntegrationEvents.Names();

    [Fact]
    public void The_v1_print_order_message_types_are_exactly_the_approved_set()
    {
        string[] approved =
        [
            "printorders.accepted.v1",
            "printorders.cancel-requested.v1",
            "printorders.completed.v1",
            "printorders.job-status-changed.v1",
            "printorders.rejected.v1",
            "printorders.submitted.v1",
        ];

        var declared = IntegrationEvents.All
            .Select(IntegrationEvents.MessageTypeOf)
            .Where(name => name?.EndsWith(".v1", StringComparison.Ordinal) == true)
            .Order(StringComparer.Ordinal);

        Assert.Equal(approved, declared);
    }

    [Fact]
    public void Every_type_that_declares_a_message_type_is_an_integration_event()
    {
        var notEvents = AssemblyReference.Assembly.GetTypes()
            .Where(type => IntegrationEvents.MessageTypeOf(type) is not null)
            .Where(type => !typeof(IIntegrationEvent).IsAssignableFrom(type))
            .Select(type => type.FullName);

        Assert.Empty(notEvents);
    }

    [Fact]
    public void Message_types_are_unique()
    {
        var names = IntegrationEvents.All.Select(IntegrationEvents.MessageTypeOf).ToList();

        Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
    }

    [Theory]
    [MemberData(nameof(Events))]
    public void Event_is_a_sealed_record(string eventName)
    {
        var type = IntegrationEvents.ByName(eventName);

        Assert.True(type.IsSealed, $"{type.Name} must be sealed.");
        Assert.NotNull(type.GetMethod("<Clone>$"));
    }

    [Theory]
    [MemberData(nameof(Events))]
    public void Event_declares_a_message_type_whose_version_matches_its_namespace(string eventName)
    {
        var type = IntegrationEvents.ByName(eventName);

        var match = MessageTypePattern().Match(IntegrationEvents.MessageTypeOf(type) ?? string.Empty);

        Assert.True(match.Success, $"{type.Name} needs a public const string MessageType like 'printorders.<event>.v<N>'.");
        Assert.EndsWith(".V" + match.Groups["version"].Value, type.Namespace, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Events))]
    public void Event_has_a_frozen_sample(string eventName)
    {
        var type = IntegrationEvents.ByName(eventName);
        var messageType = IntegrationEvents.MessageTypeOf(type)!;
        var version = messageType[(messageType.LastIndexOf('.') + 1)..];

        var path = Path.Combine(AppContext.BaseDirectory, "Samples", version, messageType + ".json");

        Assert.True(File.Exists(path), $"Add tests/Contracts/Samples/{version}/{messageType}.json for {type.Name}.");
    }

    [Fact]
    public void Nested_contract_types_are_found() => Assert.True(ContractTypes.All.Count > IntegrationEvents.All.Count);

    /// <summary>
    /// <c>IntegrationJson</c> rejects explicit nulls through the compiler's nullability metadata (ADR 0018). A type
    /// compiled with nullable checks off has none, and the rule would silently do nothing for it.
    /// </summary>
    [Fact]
    public void Contract_types_carry_nullability_annotations()
    {
        var unannotated = ContractTypes.All
            .SelectMany(ContractTypes.PropertiesOf)
            .Where(property => !property.PropertyType.IsValueType)
            .Where(property => ContractTypes.NullabilityOf(property).ReadState == NullabilityState.Unknown)
            .Select(property => $"{property.DeclaringType!.Name}.{property.Name}");

        Assert.Empty(unannotated);
    }

    /// <summary>Instants travel as <see cref="DateTimeOffset"/> in UTC, never as <see cref="DateTime"/> (ADR 0018).</summary>
    [Fact]
    public void Contract_types_have_no_DateTime_properties()
    {
        var dateTimes = ContractTypes.All
            .SelectMany(ContractTypes.PropertiesOf)
            .Where(property => new[] { property.PropertyType }.Concat(property.PropertyType.GetGenericArguments()).Contains(typeof(DateTime)))
            .Select(property => $"{property.DeclaringType!.Name}.{property.Name}");

        Assert.Empty(dateTimes);
    }

    [GeneratedRegex(@"^[a-z]+\.[a-z]+(-[a-z]+)*\.v(?<version>[1-9][0-9]*)$", RegexOptions.CultureInvariant)]
    private static partial Regex MessageTypePattern();
}
