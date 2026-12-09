using PrintY.SlicerWorker.Processes;
using PrintY.SlicerWorker.Slicing;

namespace PrintY.SlicerWorker.UnitTests.TestSupport;

/// <summary>Records each spec and plays a slicer: writes <see cref="OutputToWrite"/> as output.gcode and returns <see cref="Outcome"/>.</summary>
public sealed class FakeProcessRunner : IProcessRunner
{
    public List<ProcessSpec> Calls { get; } = [];

    public ProcessOutcome Outcome { get; set; } = new(0, false, "sliced", string.Empty, false);

    /// <summary>Written to the job folder as output.gcode; null writes nothing.</summary>
    public byte[]? OutputToWrite { get; set; } = "G1 X10 Y10"u8.ToArray();

    /// <summary>Thrown instead of running, e.g. to simulate caller cancellation.</summary>
    public Exception? ThrowOnRun { get; set; }

    /// <summary>Bytes of the input file the slicer would have read.</summary>
    public byte[]? InputSeen { get; private set; }

    public ProcessSpec LastCall => Calls[^1];

    public Task<ProcessOutcome> RunAsync(ProcessSpec spec, CancellationToken cancellationToken)
    {
        Calls.Add(spec);
        InputSeen = File.ReadAllBytes(spec.Arguments[^1]);
        if (ThrowOnRun is not null)
        {
            throw ThrowOnRun;
        }

        if (OutputToWrite is not null)
        {
            File.WriteAllBytes(Path.Join(spec.WorkingDirectory, PrusaSlicer.OutputFileName), OutputToWrite);
        }

        return Task.FromResult(Outcome);
    }
}
