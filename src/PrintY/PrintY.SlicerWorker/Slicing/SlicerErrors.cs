using BuildingBlocks.Domain.Results;

namespace PrintY.SlicerWorker.Slicing;

/// <summary>Expected failures of <see cref="ISlicer"/>.</summary>
public static class SlicerErrors
{
    public static Error InvalidRequest(IReadOnlyDictionary<string, string[]> fieldErrors) =>
        Error.Validation("Slicer.InvalidRequest", "The slice request is invalid.", fieldErrors);

    /// <summary>Only called with a name that passed <see cref="SliceRequestValidator"/>, so it is safe to echo.</summary>
    public static Error UnknownProfile(string profileName) =>
        Error.Validation("Slicer.UnknownProfile", $"No slicer profile is named '{profileName}'.");

    public static Error InputTooLarge(long maxBytes) =>
        Error.Validation("Slicer.InputTooLarge", $"The model is larger than {maxBytes} bytes.");

    public static Error OutputTooLarge(long maxBytes) =>
        Error.Failure("Slicer.OutputTooLarge", $"The G-code is larger than {maxBytes} bytes.");

    public static Error TimedOut(TimeSpan timeout) =>
        Error.Failure("Slicer.TimedOut", $"The slicer did not finish within {timeout}.");

    public static Error SlicerFailed(int exitCode) =>
        Error.Failure("Slicer.SlicerFailed", $"The slicer exited with code {exitCode}.");

    public static Error OutputMissing() =>
        Error.Failure("Slicer.OutputMissing", "The slicer exited without writing the G-code file.");
}
