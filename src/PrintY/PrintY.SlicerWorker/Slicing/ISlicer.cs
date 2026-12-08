using BuildingBlocks.Domain.Results;

namespace PrintY.SlicerWorker.Slicing;

/// <summary>
/// Port for slicing a stored model into stored G-code. Lives in the worker, not in a module: the Slicing module
/// reaches it only by message (ADR 0011). Adapter: <see cref="PrusaSlicer"/>.
/// </summary>
public interface ISlicer
{
    Task<Result<SliceResult>> SliceAsync(SliceRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// A typed slice request: storage keys for the model and the G-code, and the name of a profile from the allow-list
/// (<see cref="ProfileCatalog"/>). There are no free-form slicer options. Checked by <see cref="SliceRequestValidator"/>.
/// </summary>
public sealed record SliceRequest(string InputKey, string OutputKey, string ProfileName);

/// <summary>The G-code was stored under <paramref name="OutputKey"/>.</summary>
public sealed record SliceResult(string OutputKey, long OutputBytes);
