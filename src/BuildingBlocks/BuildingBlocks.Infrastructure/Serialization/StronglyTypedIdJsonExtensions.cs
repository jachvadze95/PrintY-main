using System.Text.Json;
using BuildingBlocks.Domain.Identifiers;
using Microsoft.Extensions.DependencyInjection;

namespace BuildingBlocks.Infrastructure.Serialization;

public static class StronglyTypedIdJsonExtensions
{
    /// <summary>
    /// Serializes every <see cref="IStronglyTypedId{TSelf}"/> in Minimal API request and response bodies as its bare
    /// GUID string. Call once per host, not per module or per ID: <c>builder.Services.AddStronglyTypedIdJson();</c>
    /// </summary>
    /// <remarks>
    /// IDs as dictionary keys are covered too. A body value or key that is not a non-empty GUID string in the
    /// <c>"D"</c> format (another string, the empty GUID, a number, an object) fails binding with 400, written as
    /// ProblemDetails when the host calls <c>AddProblemDetails()</c> and <c>UseStatusCodePages()</c>.
    /// Route and query values need no registration: IDs bind there through <see cref="IParsable{TSelf}"/>.
    /// Calling this more than once adds the converter once.
    /// </remarks>
    public static IServiceCollection AddStronglyTypedIdJson(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.ConfigureHttpJsonOptions(json => json.SerializerOptions.AddStronglyTypedIdConverters());
    }

    /// <summary>
    /// Adds <see cref="StronglyTypedIdJsonConverterFactory"/> to <paramref name="options"/> unless it is already there,
    /// for serializer options outside the HTTP pipeline (e.g. a client or a stored JSON document). Wolverine messages
    /// need no call: <c>AddMessagingHost</c> registers it on the host's message serializer.
    /// </summary>
    public static JsonSerializerOptions AddStronglyTypedIdConverters(this JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.Converters.Any(c => c is StronglyTypedIdJsonConverterFactory))
        {
            options.Converters.Add(new StronglyTypedIdJsonConverterFactory());
        }

        return options;
    }
}
