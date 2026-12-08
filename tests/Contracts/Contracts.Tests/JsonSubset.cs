using System.Text.Json.Nodes;

namespace Contracts.Tests;

/// <summary>
/// Lists where <c>expected</c> is not contained in <c>actual</c>: objects may gain properties, everything
/// else (values, array lengths, nesting) must match.
/// </summary>
internal static class JsonSubset
{
    public static IReadOnlyList<string> Differences(JsonNode? expected, JsonNode? actual, string path = "$")
    {
        return (expected, actual) switch
        {
            (JsonObject e, JsonObject a) => [.. e.SelectMany(p => a.ContainsKey(p.Key)
                ? Differences(p.Value, a[p.Key], $"{path}.{p.Key}")
                : [$"{path}.{p.Key} is missing"])],
            (JsonArray e, JsonArray a) when e.Count == a.Count =>
                [.. e.Zip(a).SelectMany((pair, i) => Differences(pair.First, pair.Second, $"{path}[{i}]"))],
            _ when JsonNode.DeepEquals(expected, actual) => [],
            _ => [$"{path}: expected {expected?.ToJsonString() ?? "null"}, got {actual?.ToJsonString() ?? "null"}"],
        };
    }
}
