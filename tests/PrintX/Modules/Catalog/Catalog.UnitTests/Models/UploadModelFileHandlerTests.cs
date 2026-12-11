using System.Security.Cryptography;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Results;
using BuildingBlocks.Testing.Storage;
using BuildingBlocks.Testing.Time;
using Catalog.Application.Features.Models.UploadModelFile;
using Catalog.Application.Models;
using Catalog.Contracts;
using Catalog.Domain;
using Catalog.Domain.Models;

namespace Catalog.UnitTests.Models;

public sealed class UploadModelFileHandlerTests
{
    private const string Owner = "owner-1";
    private const string Prefix = "catalog/models/";

    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly InMemoryFileStorage _storage = new();
    private readonly FakeModels _models = new();
    private readonly ModelFileUploadOptions _options = new() { MaxSizeBytes = 4096 };
    private readonly Model _model;

    public UploadModelFileHandlerTests()
    {
        _model = Model.Create(Owner, "Dragon", null, _clock).Value;
        _models.Stored = _model;
    }

    [Fact]
    public async Task A_valid_stl_is_stored_under_a_generated_key_and_attached()
    {
        var bytes = ModelFileTestData.BinaryStl();

        var result = await Upload("../../Dragon Final.STL", bytes);

        Assert.True(result.IsSuccess);
        Assert.Equal(new ModelFileResponse("stl", bytes.Length, IsPrintable: true), result.Value.File);
        var file = _model.File!;
        Assert.Equal(("Dragon Final.STL", ModelFileFormat.Stl, (long)bytes.Length), (file.FileName, file.Format, file.SizeBytes));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), file.Sha256);
        Assert.Equal(_clock.GetUtcNow(), file.UploadedAt);
        Assert.Matches($"^catalog/models/{_model.Id.Value:N}/[0-9a-f]{{32}}\\.stl$", file.StorageKey);
        Assert.Equal([file.StorageKey], await Keys());
        Assert.Equal(1, _models.Saves);
    }

    [Fact]
    public async Task The_stored_bytes_are_the_uploaded_bytes()
    {
        var bytes = ModelFileTestData.Obj();

        await Upload("a.obj", bytes);

        await using var stored = (await _storage.OpenReadAsync(_model.File!.StorageKey, TestContext.Current.CancellationToken)).Value;
        using var copy = new MemoryStream();
        await stored.CopyToAsync(copy, TestContext.Current.CancellationToken);
        Assert.Equal(bytes, copy.ToArray());
    }

    [Theory]
    [InlineData("a.3mf", ModelFileFormat.ThreeMf)]
    [InlineData("a.obj", ModelFileFormat.Obj)]
    public async Task Valid_3mf_and_obj_are_accepted_and_not_printable(string name, ModelFileFormat format)
    {
        var bytes = format == ModelFileFormat.ThreeMf ? ModelFileTestData.ThreeMf() : ModelFileTestData.Obj();

        var result = await Upload(name, bytes);

        Assert.False(result.Value.File!.IsPrintable);
        Assert.Equal(format, _model.File!.Format);
    }

    [Fact]
    public async Task A_3mf_without_the_model_entry_is_rejected_and_removed()
    {
        var result = await Upload("a.3mf", ModelFileTestData.ThreeMf("readme.txt"));

        Assert.Equal(CatalogErrors.ModelFileContentMismatch(ModelFileFormat.ThreeMf), result.Error);
        await AssertNothingKept();
    }

    [Theory]
    [InlineData("virus.exe")]
    [InlineData("model")]
    [InlineData("model.stl.exe")]
    public async Task Another_extension_is_rejected_before_anything_is_stored(string name)
    {
        var result = await Upload(name, ModelFileTestData.AsciiStl());

        Assert.Equal(CatalogErrors.ModelFileFormatUnsupported, result.Error);
        await AssertNothingKept();
    }

    [Fact]
    public async Task Content_that_is_not_the_extensions_format_is_rejected_and_removed()
    {
        var result = await Upload("model.stl", [.. "MZ"u8, .. new byte[100]]);

        Assert.Equal(CatalogErrors.ModelFileContentMismatch(ModelFileFormat.Stl), result.Error);
        await AssertNothingKept();
    }

    [Fact]
    public async Task An_empty_file_is_rejected()
    {
        var result = await Upload("model.stl", []);

        Assert.Equal(CatalogErrors.ModelFileEmpty, result.Error);
        await AssertNothingKept();
    }

    [Fact]
    public async Task A_file_over_the_limit_is_rejected_while_streaming_and_nothing_stays()
    {
        var source = new CountingStream(new byte[_options.MaxSizeBytes + 1_000_000]);

        var result = await Handle(Open("model.stl", source));

        Assert.Equal(CatalogErrors.ModelFileTooLarge, result.Error);
        Assert.True(source.BytesRead < _options.MaxSizeBytes + 100_000, "the handler read far past the limit");
        await AssertNothingKept();
    }

    [Fact]
    public async Task A_file_of_exactly_the_limit_is_accepted()
    {
        var bytes = ModelFileTestData.BinaryStl(triangles: (4096 - 84) / 50);
        _options.MaxSizeBytes = bytes.Length;

        Assert.True((await Upload("model.stl", bytes)).IsSuccess);
    }

    [Fact]
    public async Task A_model_that_already_has_a_file_is_a_conflict_and_the_body_is_not_read()
    {
        await Upload("a.stl", ModelFileTestData.BinaryStl());
        var opened = false;

        var result = await Handle(new(_model.Id, _ =>
        {
            opened = true;
            return Task.FromResult<Result<ModelFileUpload>>(new ModelFileUpload("b.stl", new MemoryStream()));
        }));

        Assert.Equal(CatalogErrors.ModelFileAlreadyExists, result.Error);
        Assert.False(opened);
        Assert.Single(await Keys());
    }

    [Fact]
    public async Task Another_users_model_and_an_unknown_model_are_not_found_and_the_body_is_not_read()
    {
        var opened = false;
        UploadModelFileCommand command = new(_model.Id, _ =>
        {
            opened = true;
            return Task.FromResult<Result<ModelFileUpload>>(CatalogErrors.ModelFileMissing);
        });

        var other = await UploadModelFileHandler.HandleAsync(command, new FakeUser("someone-else"), _models, _storage, _options, _clock, TestContext.Current.CancellationToken);
        _models.Stored = null;
        var unknown = await Handle(command);

        Assert.Equal(CatalogErrors.ModelNotFound, other.Error);
        Assert.Equal(CatalogErrors.ModelNotFound, unknown.Error);
        Assert.False(opened);
    }

    [Fact]
    public async Task A_failure_to_open_the_body_passes_through()
    {
        var result = await Handle(new(_model.Id, _ => Task.FromResult<Result<ModelFileUpload>>(CatalogErrors.ModelFileMissing)));

        Assert.Equal(CatalogErrors.ModelFileMissing, result.Error);
    }

    [Fact]
    public async Task Without_a_caller_subject_the_handler_fails_unauthenticated()
    {
        var result = await UploadModelFileHandler.HandleAsync(
            Open("a.stl", new MemoryStream()), new FakeUser(null), _models, _storage, _options, _clock, TestContext.Current.CancellationToken);

        Assert.Equal(CatalogErrors.Unauthenticated, result.Error);
    }

    [Fact]
    public async Task Losing_the_race_for_the_model_removes_the_stored_object()
    {
        _models.SaveSucceeds = false;

        var result = await Upload("a.stl", ModelFileTestData.BinaryStl());

        Assert.Equal(CatalogErrors.ModelFileAlreadyExists, result.Error);
        Assert.Empty(await Keys());
    }

    [Fact]
    public async Task When_saving_the_record_throws_the_stored_object_is_removed()
    {
        _models.SaveThrows = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => Upload("a.stl", ModelFileTestData.BinaryStl()));

        Assert.Empty(await Keys());
    }

    [Fact]
    public async Task A_cut_upload_removes_what_was_stored()
    {
        var result = Handle(Open("a.stl", new FailingStream(ModelFileTestData.BinaryStl())));

        await Assert.ThrowsAsync<IOException>(() => result);
        Assert.Empty(await Keys());
    }

    [Fact]
    public async Task Whatever_the_client_calls_the_file_the_key_never_contains_it()
    {
        await Upload("..\\..\\evil name;rm -rf.stl", ModelFileTestData.BinaryStl());

        Assert.DoesNotContain("evil", _model.File!.StorageKey, StringComparison.Ordinal);
        Assert.True(FileStorageKey.Validate(_model.File.StorageKey).IsSuccess);
    }

    [Fact]
    public async Task The_validator_requires_a_model_id_and_an_opener()
    {
        var validator = new UploadModelFileValidator();

        Assert.True((await validator.ValidateAsync(Open("a.stl", new MemoryStream()), TestContext.Current.CancellationToken)).IsValid);
        Assert.False((await validator.ValidateAsync(new UploadModelFileCommand(default, null!), TestContext.Current.CancellationToken)).IsValid);
    }

    private UploadModelFileCommand Open(string name, Stream content) =>
        new(_model.Id, _ => Task.FromResult<Result<ModelFileUpload>>(new ModelFileUpload(name, content)));

    private Task<Result<ModelResponse>> Upload(string name, byte[] bytes) => Handle(Open(name, new MemoryStream(bytes)));

    private Task<Result<ModelResponse>> Handle(UploadModelFileCommand command) =>
        UploadModelFileHandler.HandleAsync(command, new FakeUser(Owner), _models, _storage, _options, _clock, TestContext.Current.CancellationToken);

    private async Task<IReadOnlyList<string>> Keys() =>
        (await _storage.ListAsync(Prefix, TestContext.Current.CancellationToken)).Value;

    private async Task AssertNothingKept()
    {
        Assert.Empty(await Keys());
        Assert.Null(_model.File);
        Assert.Equal(0, _models.Saves);
    }

    private sealed class CountingStream(byte[] bytes) : MemoryStream(bytes)
    {
        public long BytesRead { get; private set; }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await base.ReadAsync(buffer, cancellationToken);
            BytesRead += read;
            return read;
        }
    }

    private sealed class FailingStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (Position > 0)
            {
                throw new IOException("The client went away.");
            }

            return await base.ReadAsync(buffer[..10], cancellationToken);
        }
    }

    private sealed class FakeUser(string? subject) : ICurrentUser
    {
        public bool IsAuthenticated => subject is not null;

        public string? Subject => subject;

        public bool IsInRole(string role) => false;
    }

    private sealed class FakeModels : IModelRepository
    {
        public Model? Stored { get; set; }

        public bool SaveSucceeds { get; set; } = true;

        public bool SaveThrows { get; set; }

        public int Saves { get; private set; }

        public void Add(Model model) => throw new NotSupportedException();

        public Task<Model?> GetOwnedAsync(ModelId id, string ownerId, CancellationToken cancellationToken) =>
            Task.FromResult(Stored is { } m && m.Id == id && m.OwnerId == ownerId ? m : null);

        public Task<bool> TrySaveAsync(CancellationToken cancellationToken)
        {
            if (SaveThrows)
            {
                throw new InvalidOperationException("The database is down.");
            }

            if (SaveSucceeds)
            {
                Saves++;
            }

            return Task.FromResult(SaveSucceeds);
        }
    }
}
