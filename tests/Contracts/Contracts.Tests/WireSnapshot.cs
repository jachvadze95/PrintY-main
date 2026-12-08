namespace Contracts.Tests;

/// <summary>
/// Compares JSON with a committed snapshot in <c>tests/Contracts/Contracts.Tests/Snapshots</c>. On a
/// mismatch the actual JSON is written next to the test output as <c>&lt;name&gt;.received.json</c>, so a
/// deliberate additive change can be copied into the snapshot after review.
/// </summary>
internal static class WireSnapshot
{
    private static readonly string _root = Path.Combine(AppContext.BaseDirectory, "Snapshots");

    public static void Matches(string name, string actualJson)
    {
        var snapshotPath = Path.Combine(_root, name + ".json");
        var expected = File.Exists(snapshotPath) ? File.ReadAllText(snapshotPath).ReplaceLineEndings("\n").TrimEnd() : null;
        var actual = actualJson.ReplaceLineEndings("\n").TrimEnd();

        if (expected != actual)
        {
            var receivedPath = Path.Combine(_root, name + ".received.json");
            Directory.CreateDirectory(_root);
            File.WriteAllText(receivedPath, actual + "\n");
            Assert.Fail(
                $"The JSON of {name} differs from Snapshots/{name}.json. Actual output: {receivedPath}. " +
                "Within V1 only added properties are allowed (ADR 0016).");
        }
    }
}
