using System.Globalization;
using BuildingBlocks.Testing.Time;
using Jobs.Domain;
using Jobs.Domain.PrintJobs;

namespace Jobs.UnitTests.PrintJobs;

public sealed class PrintJobTests
{
    private const string ModelKey = "jobs/models/0193a1b2/model.stl";

    private static readonly FleetOrganizationId _organizationId = FleetOrganizationId.From(Guid.CreateVersion7());
    private static readonly FleetPrinterId _printerId = FleetPrinterId.From(Guid.CreateVersion7());
    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Creating_a_job_keeps_its_owner_printer_and_key_and_queues_it()
    {
        var job = PrintJob.Create(_organizationId, _printerId, ModelKey, " Use the red filament ", _clock).Value;

        Assert.Equal(
            (_organizationId, _printerId, ModelKey, "Use the red filament", PrintJobStatus.Queued, _clock.GetUtcNow()),
            (job.OrganizationId, job.PrinterId, job.ModelKey, job.Comment, job.Status, job.CreatedAt));
    }

    [Fact]
    public void A_job_without_a_printer_is_accepted()
    {
        var job = PrintJob.Create(_organizationId, printerId: null, ModelKey, comment: null, _clock).Value;

        Assert.Null(job.PrinterId);
        Assert.Equal(PrintJobStatus.Queued, job.Status);
    }

    [Fact]
    public void The_id_is_a_version_7_guid_stamped_by_the_clock()
    {
        var job = PrintJob.Create(_organizationId, _printerId, ModelKey, null, _clock).Value;

        Assert.Equal(7, job.Id.Value.Version);
        Assert.Equal(_clock.GetUtcNow().ToUnixTimeMilliseconds(), UnixMilliseconds(job.Id.Value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_comment_becomes_null(string? comment)
    {
        var job = PrintJob.Create(_organizationId, _printerId, ModelKey, comment, _clock).Value;

        Assert.Null(job.Comment);
    }

    [Fact]
    public void A_comment_is_stored_in_NFC()
    {
        var job = PrintJob.Create(_organizationId, _printerId, ModelKey, "Cafe\u0301", _clock).Value;

        Assert.Equal("Caf\u00e9", job.Comment);
    }

    [Fact]
    public void A_comment_of_the_maximum_length_after_trimming_is_accepted()
    {
        var job = PrintJob.Create(_organizationId, _printerId, ModelKey, " " + new string('a', PrintJob.CommentMaxLength) + " ", _clock);

        Assert.True(job.IsSuccess);
    }

    [Fact]
    public void A_comment_over_the_maximum_length_fails()
    {
        var result = PrintJob.Create(_organizationId, _printerId, ModelKey, new string('a', PrintJob.CommentMaxLength + 1), _clock);

        Assert.Equal(JobsErrors.PrintJobCommentInvalid, result.Error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void A_missing_model_key_fails(string? key)
    {
        var result = PrintJob.Create(_organizationId, _printerId, key!, null, _clock);

        Assert.Equal(JobsErrors.PrintJobModelKeyInvalid, result.Error);
    }

    [Fact]
    public void A_model_key_over_the_column_size_fails()
    {
        var result = PrintJob.Create(_organizationId, _printerId, new string('a', PrintJob.ModelKeyMaxLength + 1), null, _clock);

        Assert.Equal(JobsErrors.PrintJobModelKeyInvalid, result.Error);
    }

    [Fact]
    public void A_model_key_of_the_column_size_is_accepted()
    {
        var result = PrintJob.Create(_organizationId, _printerId, new string('a', PrintJob.ModelKeyMaxLength), null, _clock);

        Assert.True(result.IsSuccess);
    }

    private static long UnixMilliseconds(Guid id) => long.Parse(id.ToString("N")[..12], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}
