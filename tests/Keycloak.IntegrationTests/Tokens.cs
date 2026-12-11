using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Keycloak.IntegrationTests;

/// <summary>Reads the claims of a JWT without validating it: the tests check what Keycloak put in it, not its signature.</summary>
internal static class Tokens
{
    public static JsonObject Claims(string jwt)
    {
        var payload = jwt.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');
        return JsonNode.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(payload)))!.AsObject();
    }

    /// <summary>The <c>aud</c> claim, which is a string for one audience and an array for several.</summary>
    public static IReadOnlyList<string> Audiences(JsonObject claims) => claims["aud"] switch
    {
        JsonArray array => array.Select(a => a!.GetValue<string>()).ToList(),
        JsonValue value => [value.GetValue<string>()],
        _ => [],
    };

    public static IReadOnlyList<string> RealmRoles(JsonObject claims) =>
        claims["realm_access"]?["roles"]?.AsArray().Select(r => r!.GetValue<string>()).ToList() ?? [];

    public static string Type(JsonObject claims) => claims["typ"]!.GetValue<string>();

    public static string Describe(JsonObject claims) => JsonSerializer.Serialize(claims);
}
