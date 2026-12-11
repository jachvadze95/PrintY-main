namespace PrintY.SlicerWorker.UnitTests.TestSupport;

/// <summary>
/// Tests that start real processes. On Linux the test host is the child subreaper and each run sweeps all of its
/// children, so these never run in parallel with each other.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class RealProcesses
{
    public const string Name = "Real processes";
}
