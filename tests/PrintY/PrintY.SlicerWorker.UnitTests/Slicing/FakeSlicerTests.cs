using PrintY.SlicerWorker.Slicing;
using PrintY.SlicerWorker.UnitTests.TestSupport;

namespace PrintY.SlicerWorker.UnitTests.Slicing;

public sealed class FakeSlicerTests
{
    [Fact]
    public async Task The_fake_records_the_request_and_succeeds_for_its_output_key()
    {
        var slicer = new FakeSlicer();

        var result = await slicer.SliceAsync(SlicerHarness.ValidRequest, TestContext.Current.CancellationToken);

        Assert.Equal(SlicerHarness.OutputKey, result.Value.OutputKey);
        Assert.Equal([SlicerHarness.ValidRequest], slicer.Requests);
    }

    [Fact]
    public async Task The_fake_returns_the_configured_error()
    {
        var slicer = new FakeSlicer { Error = SlicerErrors.OutputMissing() };

        var result = await slicer.SliceAsync(SlicerHarness.ValidRequest, TestContext.Current.CancellationToken);

        Assert.Equal(SlicerErrors.OutputMissing(), result.Error);
    }
}
