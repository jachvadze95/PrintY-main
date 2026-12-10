using BuildingBlocks.Domain.Identifiers;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace BuildingBlocks.Infrastructure.Hosting;

/// <summary>
/// Describes every strongly typed ID (<see cref="IStronglyTypedId{TSelf}"/>) in the OpenAPI document as it is on the
/// wire: <c>{ "type": "string", "format": "uuid" }</c>, a bare GUID (<c>AddStronglyTypedIdJson</c>, route and query
/// binding). Without it an ID is an empty schema, and generated clients type it as <c>unknown</c>.
/// </summary>
internal sealed class StronglyTypedIdSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(context);

        // A route or query parameter binds through IParsable, so its schema is described from the parameter's type.
        var type = context.ParameterDescription?.Type ?? context.JsonTypeInfo.Type;
        var underlying = Nullable.GetUnderlyingType(type);
        if (!StronglyTypedId.IsIdType(underlying ?? type))
        {
            return Task.CompletedTask;
        }

        schema.Type = underlying is null ? JsonSchemaType.String : JsonSchemaType.String | JsonSchemaType.Null;
        schema.Format = "uuid";
        schema.Properties?.Clear();
        schema.Required?.Clear();
        return Task.CompletedTask;
    }
}
