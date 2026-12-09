using System.Reflection;

namespace Contracts.Tests;

/// <summary>Reflection helpers over every event declared in <c>src/Contracts</c>.</summary>
internal static class IntegrationEvents
{
    public static IReadOnlyList<Type> All { get; } =
    [
        .. AssemblyReference.Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IIntegrationEvent).IsAssignableFrom(type))
            .OrderBy(type => type.FullName, StringComparer.Ordinal),
    ];

    public static TheoryData<string> Names() => [.. All.Select(type => type.FullName!)];

    public static Type ByName(string fullName) => All.Single(type => type.FullName == fullName);

    /// <summary>The value of the type's <c>public const string MessageType</c>, or null when it has none.</summary>
    public static string? MessageTypeOf(Type type) =>
        type.GetField("MessageType", BindingFlags.Public | BindingFlags.Static) is { IsLiteral: true } field
            ? field.GetRawConstantValue() as string
            : null;

    public static Type ByMessageType(string messageType) => All.Single(type => MessageTypeOf(type) == messageType);
}
