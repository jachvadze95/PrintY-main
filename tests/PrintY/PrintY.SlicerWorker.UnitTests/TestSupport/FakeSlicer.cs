using BuildingBlocks.Domain.Results;
using PrintY.SlicerWorker.Slicing;

namespace PrintY.SlicerWorker.UnitTests.TestSupport;

/// <summary>
/// Fake <see cref="ISlicer"/> for code that consumes the port (the Y5 message handler, #28): records requests and
/// returns <see cref="Error"/> when set, otherwise a success for the request's output key.
/// </summary>
public sealed class FakeSlicer : ISlicer
{
    public List<SliceRequest> Requests { get; } = [];

    public Error? Error { get; set; }

    public Task<Result<SliceResult>> SliceAsync(SliceRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        Requests.Add(request);
        return Task.FromResult(Error is null
            ? Result.Success(new SliceResult(request.OutputKey, 0))
            : Result.Failure<SliceResult>(Error));
    }
}
