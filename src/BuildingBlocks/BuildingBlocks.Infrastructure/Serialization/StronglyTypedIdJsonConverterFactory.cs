using System.Text.Json;
using System.Text.Json.Serialization;
using BuildingBlocks.Domain.Identifiers;

namespace BuildingBlocks.Infrastructure.Serialization;

/// <summary>
/// Creates a <see cref="StronglyTypedIdJsonConverter{TId}"/> for every type that implements
/// <see cref="IStronglyTypedId{TSelf}"/> of itself, so no ID needs its own converter registration. Nullable IDs are
/// handled by System.Text.Json on top of the same converter.
/// </summary>
public sealed class StronglyTypedIdJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert)
    {
        ArgumentNullException.ThrowIfNull(typeToConvert);
        return StronglyTypedId.IsIdType(typeToConvert);
    }

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(typeof(StronglyTypedIdJsonConverter<>).MakeGenericType(typeToConvert))!;
}
