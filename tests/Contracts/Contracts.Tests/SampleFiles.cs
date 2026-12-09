using System.Text.RegularExpressions;

namespace Contracts.Tests;

/// <summary>
/// Frozen samples in <c>tests/Contracts/Samples</c> (ADR 0016, ADR 0018), named
/// <c>v&lt;N&gt;/&lt;MessageType&gt;[.&lt;variant&gt;].json</c>. The message type is the file name up to and including its
/// first <c>.v&lt;N&gt;</c> segment.
/// </summary>
internal static partial class SampleFiles
{
    public const string NullsVariant = "nulls";

    public static string Root { get; } = Path.Combine(AppContext.BaseDirectory, "Samples");

    /// <summary>Every sample as a path relative to <see cref="Root"/>, with forward slashes.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        .. Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(Root, path).Replace('\\', '/'))
            .Order(StringComparer.Ordinal),
    ];

    public static string Read(string sample) => File.ReadAllText(Path.Combine(Root, sample));

    public static string PathOf(string messageType, string? variant = null)
    {
        var version = messageType[(messageType.LastIndexOf('.') + 1)..];
        return $"{version}/{messageType}{(variant is null ? string.Empty : "." + variant)}.json";
    }

    public static Match Parse(string sample) => NamePattern().Match(sample);

    public static string MessageTypeOf(string sample) =>
        Parse(sample) is { Success: true } match
            ? match.Groups["messageType"].Value
            : throw new ArgumentException($"'{sample}' does not follow v<N>/<MessageType>[.<variant>].json.", nameof(sample));

    [GeneratedRegex(
        @"^v(?<folder>[1-9][0-9]*)/(?<messageType>[a-z]+\.[a-z]+(-[a-z]+)*\.v(?<version>[1-9][0-9]*))(\.(?<variant>[a-z0-9]+(-[a-z0-9]+)*))?\.json$",
        RegexOptions.CultureInvariant)]
    private static partial Regex NamePattern();
}
