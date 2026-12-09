using System.Reflection;

namespace Contracts.Tests;

/// <summary>Reflection over every type that travels on the wire: the events and the records nested in them.</summary>
internal static class ContractTypes
{
    private static readonly NullabilityInfoContext _nullability = new();

    /// <summary>Every event and every <c>src/Contracts</c> type reachable from its properties, including list elements.</summary>
    public static IReadOnlyList<Type> All { get; } = Reachable();

    public static IEnumerable<PropertyInfo> PropertiesOf(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance);

    public static NullabilityInfo NullabilityOf(PropertyInfo property)
    {
        // NullabilityInfoContext is not thread-safe, and xUnit runs test classes in parallel.
        lock (_nullability)
        {
            return _nullability.Create(property);
        }
    }

    public static bool IsNullable(PropertyInfo property) => NullabilityOf(property).ReadState == NullabilityState.Nullable;

    /// <summary>The nullable properties of the event and of the records nested in it.</summary>
    public static IReadOnlyList<PropertyInfo> NullablePropertiesOf(Type eventType) =>
        [.. ReachableFrom(eventType).SelectMany(PropertiesOf).Where(IsNullable)];

    /// <summary>Paths of the nullable properties that hold a value, anywhere in <paramref name="message"/>'s object graph.</summary>
    public static IReadOnlyList<string> NullablePropertiesWithAValue(object message, string path = "$") =>
    [
        .. PropertiesOf(message.GetType()).SelectMany(property => property.GetValue(message) switch
        {
            null => [],
            _ when IsNullable(property) => [$"{path}.{property.Name}"],
            System.Collections.IEnumerable list and not string =>
                list.Cast<object>().SelectMany((item, i) => NestedWithAValue(item, $"{path}.{property.Name}[{i}]")),
            var value => NestedWithAValue(value, $"{path}.{property.Name}"),
        }),
    ];

    /// <summary>The <c>src/Contracts</c> type a property holds: itself, or the element of a list.</summary>
    public static Type? ContractTypeOf(Type propertyType) =>
        new[] { propertyType }.Concat(propertyType.GetGenericArguments())
            .FirstOrDefault(type => type.Assembly == AssemblyReference.Assembly);

    private static IReadOnlyList<string> NestedWithAValue(object value, string path) =>
        value.GetType().Assembly == AssemblyReference.Assembly ? NullablePropertiesWithAValue(value, path) : [];

    private static List<Type> Reachable() =>
        [.. IntegrationEvents.All.SelectMany(ReachableFrom).Distinct().OrderBy(type => type.FullName, StringComparer.Ordinal)];

    private static List<Type> ReachableFrom(Type root)
    {
        var found = new List<Type> { root };
        for (var i = 0; i < found.Count; i++)
        {
            var nested = PropertiesOf(found[i])
                .Select(property => ContractTypeOf(property.PropertyType))
                .OfType<Type>()
                .Where(type => !found.Contains(type));
            found.AddRange(nested.Distinct());
        }

        return found;
    }
}
