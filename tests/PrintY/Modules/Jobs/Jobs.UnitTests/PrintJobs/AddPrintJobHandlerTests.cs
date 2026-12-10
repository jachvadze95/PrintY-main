using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Results;
using BuildingBlocks.Testing.Storage;
using BuildingBlocks.Testing.Time;
using Fleet.Contracts;
using Jobs.Application.Features.PrintJobs.AddPrintJob;
using Jobs.Application.PrintJobs;
using Jobs.Contracts;
using Jobs.Domain;
using Jobs.Domain.PrintJobs;
using Wolverine;

namespace Jobs.UnitTests.PrintJobs;

/// <summary>The handler's branches around Fleet's <see cref="FindPrinter"/> answer and the model file, with Wolverine's test bus.</summary>
public sealed class AddPrintJobHandlerTests
{
    private const string ModelKey = "jobs/models/0193a1b2/model.stl";

    private static readonly PrinterId _printerId = PrinterId.New();
    private static readonly OrganizationId _organizationId = OrganizationId.New();
    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly TestMessageContext _bus = new();
    private readonly InMemoryFileStorage _storage = new();
    private readonly FakePrintJobRepository _printJobs = new();

    [Fact]
    public async Task A_known_printer_and_an_existing_file_get_the_job_added_with_the_printers_organization()
    {
        AnswerFound();
        await StoreModelAsync();

        var result = await HandleAsync();

        var added = Assert.Single(_printJobs.Added);
        Assert.Equal(
            new PrintJobResponse(added.Id, _organizationId, _printerId, ModelKey, "Red", "Queued", _clock.GetUtcNow()),
            result.Value);
    }

    [Fact]
    public async Task A_printer_Fleet_does_not_find_is_a_Jobs_not_found()
    {
        Answer(Error.NotFound("Fleet.Printer.NotFound", "The printer does not exist."));
        await StoreModelAsync();

        var result = await HandleAsync();

        Assert.Equal(JobsErrors.PrinterNotFound, result.Error);
        Assert.Empty(_printJobs.Added);
    }

    [Fact]
    public async Task Any_other_failure_from_Fleet_passes_through_unchanged()
    {
        var failure = Error.Failure("Fleet.Something.Broken", "Something else went wrong.");
        Answer(failure);

        var result = await HandleAsync();

        Assert.Equal(failure, result.Error);
        Assert.Empty(_printJobs.Added);
    }

    [Fact]
    public async Task A_missing_model_file_fails_with_the_domain_rule()
    {
        AnswerFound();

        var result = await HandleAsync();

        Assert.Equal(JobsErrors.PrintJobModelFileNotFound, result.Error);
        Assert.Empty(_printJobs.Added);
    }

    [Fact]
    public async Task A_failure_of_the_storage_passes_through_unchanged()
    {
        AnswerFound();
        var failure = Error.Failure("FileStorage.Broken", "The disk is gone.");

        var result = await AddPrintJobHandler.HandleAsync(
            Command(), _bus, new FailingStorage(failure), _printJobs, _clock, TestContext.Current.CancellationToken);

        Assert.Equal(failure, result.Error);
        Assert.Empty(_printJobs.Added);
    }

    [Fact]
    public async Task A_key_outside_the_prefix_fails_even_without_the_validator()
    {
        AnswerFound();

        var result = await AddPrintJobHandler.HandleAsync(
            Command("slicer/work/0193a1b2/model.stl"), _bus, _storage, _printJobs, _clock, TestContext.Current.CancellationToken);

        Assert.Equal(JobsErrors.PrintJobModelKeyInvalid, result.Error);
        Assert.Empty(_printJobs.Added);
    }

    private static AddPrintJobCommand Command(string key = ModelKey) => new(_printerId, key, " Red ");

    private void AnswerFound() =>
        Answer(new PrinterSummary(_printerId, SiteId.New(), _organizationId));

    private void Answer(Result<PrinterSummary> answer) =>
        _bus.WhenInvokedMessageOf<FindPrinter>(query => query.PrinterId == _printerId).RespondWith(answer);

    private async Task StoreModelAsync() =>
        Assert.True((await _storage.SaveAsync(ModelKey, new MemoryStream([1, 2, 3]), TestContext.Current.CancellationToken)).IsSuccess);

    private Task<Result<PrintJobResponse>> HandleAsync() =>
        AddPrintJobHandler.HandleAsync(Command(), _bus, _storage, _printJobs, _clock, TestContext.Current.CancellationToken);

    private sealed class FakePrintJobRepository : IPrintJobRepository
    {
        public List<PrintJob> Added { get; } = [];

        public void Add(PrintJob printJob) => Added.Add(printJob);

        public Task<PrintJob?> GetAsync(PrintJobId id, CancellationToken cancellationToken) =>
            Task.FromResult(Added.SingleOrDefault(j => j.Id == id));
    }

    private sealed class FailingStorage(Error error) : IFileStorage
    {
        public Task<Result<bool>> ExistsAsync(string key, CancellationToken cancellationToken) => Task.FromResult(Result.Failure<bool>(error));

        public Task<Result> SaveAsync(string key, Stream content, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Result<Stream>> OpenReadAsync(string key, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Result> DeleteAsync(string key, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Result<IReadOnlyList<string>>> ListAsync(string prefix, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
