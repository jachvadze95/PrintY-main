using System.Collections.Concurrent;
using System.Reflection;
using Wolverine.Util;

namespace BuildingBlocks.Infrastructure.Serialization;

/// <summary>The integration events a host registered with <c>AddIntegrationEvents</c>, with their message type names.</summary>
internal sealed class IntegrationEventRegistry
{
    /// <summary>The constant every integration event declares: its stable wire name and Wolverine message type name (ADR 0016).</summary>
    public const string MessageTypeField = "MessageType";

    private readonly ConcurrentDictionary<Type, string> _names = new();

    public IReadOnlyCollection<Type> Types => [.. _names.Keys];

    public bool Contains(Type type) => _names.ContainsKey(type);

    public void Add(Type type, string name) => _names[type] = name;

    /// <summary>The <c>public const string MessageType</c> of <paramref name="type"/>, or <see langword="null"/>.</summary>
    public static string? MessageTypeOf(Type type) =>
        type.GetField(MessageTypeField, BindingFlags.Public | BindingFlags.Static) is { IsLiteral: true } field
            ? field.GetRawConstantValue() as string
            : null;
}

/// <summary>
/// Wolverine's message type name for registered integration events: their <c>MessageType</c> constant, so
/// <c>src/Contracts</c> needs no Wolverine attribute. Every other type is left to Wolverine's own naming.
/// </summary>
/// <remarks>
/// Wolverine's naming strategies and its name cache are static, shared by every host in the process. Names are
/// therefore kept here, process-wide: registering the same type with the same name again is a no-op, and the strategy
/// is inserted once (<see cref="WolverineMessageNaming.InsertFirst{T}"/>, which also clears the name cache).
/// <see cref="IntegrationEventExtensions.AddIntegrationEvents"/> inserts it. Wolverine's strategy list is not
/// thread-safe, so test assemblies that start several hosts in parallel call <see cref="Install"/> before any starts.
/// </remarks>
public sealed class IntegrationEventNaming : IMessageTypeNaming
{
    private static readonly ConcurrentDictionary<Type, string> _names = new();
    private static readonly ConcurrentDictionary<string, Type> _types = new(StringComparer.Ordinal);
    private static readonly Lock _gate = new();
    private static bool _inserted;

    /// <summary>Inserts the strategy first in Wolverine's naming list, once per process. Safe to call again.</summary>
    public static void Install()
    {
        lock (_gate)
        {
            if (!_inserted)
            {
                WolverineMessageNaming.InsertFirst<IntegrationEventNaming>();
                _inserted = true;
            }
        }
    }

    public bool TryDetermineName(Type messageType, out string messageTypeName) =>
        _names.TryGetValue(messageType, out messageTypeName!);

    /// <summary>The type another registration in this process already gave <paramref name="name"/>, if not <paramref name="type"/>.</summary>
    internal static Type? OtherTypeNamed(string name, Type type) =>
        _types.TryGetValue(name, out var registered) && registered != type ? registered : null;

    /// <summary>
    /// Names <paramref name="types"/>, inserting the strategy on first use. Fails when a type was already given another
    /// name in this process, by Wolverine's cache or by an earlier registration.
    /// </summary>
    internal static void Register(IReadOnlyDictionary<Type, string> types)
    {
        lock (_gate)
        {
            foreach (var (type, name) in types)
            {
                if (_names.TryGetValue(type, out var registered) && registered != name)
                {
                    throw new InvalidOperationException(
                        $"Integration event {type.FullName} is already registered in this process as '{registered}', so it "
                        + $"cannot also be named '{name}'. A type has one MessageType for the life of the process.");
                }
            }

            foreach (var (type, name) in types)
            {
                _names.TryAdd(type, name);
                _types.TryAdd(name, type);
            }
        }

        Install();

        foreach (var (type, name) in types)
        {
            if (type.ToMessageTypeName() is var actual && actual != name)
            {
                throw new InvalidOperationException(
                    $"Integration event {type.FullName} has the Wolverine message type name '{actual}', not '{name}': it was named "
                    + "before AddIntegrationEvents ran. Register integration events while configuring Wolverine, before the host starts.");
            }
        }
    }
}
