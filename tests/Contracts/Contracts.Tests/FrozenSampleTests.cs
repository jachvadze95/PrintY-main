using System.Text.Json;
using System.Text.Json.Nodes;
using BuildingBlocks.Infrastructure.Serialization;

namespace Contracts.Tests;

/// <summary>
/// Backward-compatibility gate (ADR 0016). Files in <c>tests/Contracts/Samples</c> are frozen once released:
/// new samples may be added, existing ones are never edited. Every sample must still deserialize with the
/// current types, and serializing the result again must keep every field of the sample with the same value.
/// </summary>
public sealed class FrozenSampleTests
{
    private static readonly string _samplesRoot = Path.Combine(AppContext.BaseDirectory, "Samples");

    public static TheoryData<string> Samples() =>
    [
        .. Directory.EnumerateFiles(_samplesRoot, "*.json", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(_samplesRoot, path).Replace('\\', '/'))
            .Order(StringComparer.Ordinal),
    ];

    [Fact]
    public void Samples_exist() => Assert.NotEmpty(Samples());

    [Theory]
    [MemberData(nameof(Samples))]
    public void Sample_still_reads_and_writes_with_the_current_types(string sample)
    {
        var json = File.ReadAllText(Path.Combine(_samplesRoot, sample));
        var type = IntegrationEvents.ByMessageType(Path.GetFileNameWithoutExtension(sample));

        var message = JsonSerializer.Deserialize(json, type, IntegrationJson.Options);
        var written = JsonSerializer.SerializeToNode(message, type, IntegrationJson.Options);

        Assert.Equal([], JsonSubset.Differences(JsonNode.Parse(json), written));
    }
}
