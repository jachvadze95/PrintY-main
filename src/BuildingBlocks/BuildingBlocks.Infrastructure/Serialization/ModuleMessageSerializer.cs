using System.Text.Json;
using Wolverine;
using Wolverine.Runtime.Serialization;

namespace BuildingBlocks.Infrastructure.Serialization;

/// <summary>
/// The one Wolverine serializer of a module host (<c>AddMessagingHost</c>), <c>application/json</c> on every endpoint.
/// It picks its options by message type: integration events registered with <c>AddIntegrationEvents</c> use
/// <see cref="IntegrationJson.Options"/> (ADR 0016, ADR 0018); every other message uses Wolverine's default options
/// with the strongly typed ID converters. Writing selects by the message's runtime type, reading by the type
/// Wolverine resolved from the envelope's message type name.
/// </summary>
/// <remarks>
/// One serializer, not one per endpoint: under <c>MultipleHandlerBehavior.Separated</c> each handler of an event has
/// its own local queue, so a serializer set per endpoint would miss them (#110).
/// </remarks>
public sealed class ModuleMessageSerializer : IMessageSerializer
{
    private readonly SystemTextJsonSerializer _module;
    // A copy: Wolverine's serializer adjusts the options it is given, and IntegrationJson.Options is read-only.
    private readonly SystemTextJsonSerializer _integration = new(new JsonSerializerOptions(IntegrationJson.Options));
    private readonly IntegrationEventRegistry _integrationEvents;

    internal ModuleMessageSerializer(JsonSerializerOptions moduleOptions, IntegrationEventRegistry integrationEvents)
    {
        _module = new SystemTextJsonSerializer(moduleOptions);
        _integrationEvents = integrationEvents;
    }

    public string ContentType => EnvelopeConstants.JsonContentType;

    /// <summary>Whether <paramref name="messageType"/> is written and read with <see cref="IntegrationJson.Options"/>.</summary>
    public bool UsesIntegrationJson(Type messageType) => _integrationEvents.Contains(messageType);

    public byte[] Write(Envelope envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        return For(envelope.Message?.GetType()).Write(envelope);
    }

    public object ReadFromData(Type messageType, Envelope envelope) => For(messageType).ReadFromData(messageType, envelope);

    public object ReadFromData(byte[] data) => _module.ReadFromData(data);

    public byte[] WriteMessage(object message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return For(message.GetType()).WriteMessage(message);
    }

    private SystemTextJsonSerializer For(Type? messageType) =>
        messageType is not null && _integrationEvents.Contains(messageType) ? _integration : _module;
}
