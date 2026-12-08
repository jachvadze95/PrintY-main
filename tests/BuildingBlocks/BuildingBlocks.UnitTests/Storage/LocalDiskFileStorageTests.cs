using BuildingBlocks.Application.Storage;
using BuildingBlocks.Infrastructure.Storage;

namespace BuildingBlocks.UnitTests.Storage;

/// <summary>Runs the shared contract plus disk-specific cases on a fresh temp directory per test.</summary>
public sealed class LocalDiskFileStorageTests : FileStorageContractTests, IDisposable
{
    private readonly DirectoryInfo _sandbox = Directory.CreateTempSubdirectory("printverse-storage-");
    private readonly string _root;

    public LocalDiskFileStorageTests()
    {
        _root = Path.Combine(_sandbox.FullName, "root");
        Storage = new LocalDiskFileStorage(_root);
    }

    protected override IFileStorage Storage { get; }

    public void Dispose() => _sandbox.Delete(recursive: true);

    [Fact]
    public async Task A_key_is_stored_at_the_matching_path_under_the_root()
    {
        await SaveTextAsync("catalog/models/01/v1.stl", "solid");

        Assert.Equal("solid", await File.ReadAllTextAsync(Path.Combine(_root, "catalog", "models", "01", "v1.stl"), Ct));
    }

    [Fact]
    public async Task A_traversal_key_writes_nothing_outside_the_root()
    {
        await Storage.SaveAsync("../escape.stl", Text("x"), Ct);

        Assert.False(File.Exists(Path.Combine(_sandbox.FullName, "escape.stl")));
    }

    [Fact]
    public async Task A_traversal_key_cannot_read_a_file_next_to_the_root()
    {
        await File.WriteAllTextAsync(Path.Combine(_sandbox.FullName, "secret.txt"), "secret", Ct);

        var result = await Storage.OpenReadAsync("../secret.txt", Ct);

        Assert.Equal("FileStorage.InvalidKey", result.Error.Code);
    }

    [Fact]
    public async Task A_sibling_folder_sharing_the_root_name_prefix_is_not_listed()
    {
        Directory.CreateDirectory(_root + "-other");
        await File.WriteAllTextAsync(Path.Combine(_root + "-other", "a.bin"), "x", Ct);
        await SaveTextAsync("b.bin", "x");

        var result = await Storage.ListAsync(string.Empty, Ct);

        Assert.Equal(["b.bin"], result.Value);
    }

    [Fact]
    public async Task A_failed_write_keeps_the_previous_content_and_leaves_no_temp_file()
    {
        await SaveTextAsync("a/v1.stl", "original");

        await Assert.ThrowsAsync<IOException>(() => Storage.SaveAsync("a/v1.stl", new FailingStream(), Ct));

        Assert.Equal("original", await ReadTextAsync("a/v1.stl"));
        Assert.Equal(["v1.stl"], Directory.GetFiles(Path.Combine(_root, "a")).Select(Path.GetFileName));
    }

    [Fact]
    public async Task A_cancelled_write_keeps_the_previous_content_and_leaves_no_temp_file()
    {
        await SaveTextAsync("a/v1.stl", "original");
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Storage.SaveAsync("a/v1.stl", Text("new"), cancelled.Token));

        Assert.Equal("original", await ReadTextAsync("a/v1.stl"));
        Assert.Equal(["v1.stl"], Directory.GetFiles(Path.Combine(_root, "a")).Select(Path.GetFileName));
    }

    [Fact]
    public async Task List_skips_files_whose_names_are_not_valid_keys()
    {
        await SaveTextAsync("a/v1.stl", "x");
        await File.WriteAllTextAsync(Path.Combine(_root, "a", ".upload-leftover.tmp"), "x", Ct);
        await File.WriteAllTextAsync(Path.Combine(_root, "a", "Upper Case.txt"), "x", Ct);

        var result = await Storage.ListAsync("a/", Ct);

        Assert.Equal(["a/v1.stl"], result.Value);
    }

    [Fact]
    public async Task Deleting_the_last_key_leaves_no_empty_folders_but_keeps_the_root()
    {
        await SaveTextAsync("catalog/models/01/v1.stl", "x");

        await Storage.DeleteAsync("catalog/models/01/v1.stl", Ct);

        Assert.True(Directory.Exists(_root));
        Assert.Empty(Directory.EnumerateFileSystemEntries(_root));
    }

    [Fact]
    public async Task Deleting_a_key_keeps_folders_that_still_hold_other_keys()
    {
        await SaveTextAsync("catalog/models/01/v1.stl", "x");
        await SaveTextAsync("catalog/thumbs/01.png", "x");

        await Storage.DeleteAsync("catalog/models/01/v1.stl", Ct);

        Assert.Equal([Path.Combine(_root, "catalog", "thumbs")], Directory.GetDirectories(Path.Combine(_root, "catalog")));
    }

    [Fact]
    public async Task A_key_can_be_deleted_while_a_reader_has_it_open()
    {
        await SaveTextAsync("a/v1.stl", "original");
        var open = await Storage.OpenReadAsync("a/v1.stl", Ct);
        await using var reader = open.Value;

        var deleted = await Storage.DeleteAsync("a/v1.stl", Ct);

        Assert.True(deleted.IsSuccess);
        Assert.False((await Storage.ExistsAsync("a/v1.stl", Ct)).Value);
    }

    [Fact]
    public void A_relative_root_is_rejected() =>
        Assert.Throws<ArgumentException>(() => new LocalDiskFileStorage(Path.Combine("relative", "root")));

    [Fact]
    public void A_filesystem_root_is_rejected() =>
        Assert.Throws<ArgumentException>(() => new LocalDiskFileStorage(Path.GetPathRoot(Path.GetTempPath())!));

    private sealed class FailingStream : MemoryStream
    {
        public FailingStream()
            : base([1, 2, 3])
        {
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new IOException("Upload interrupted.");

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            throw new IOException("Upload interrupted.");

        public override int Read(byte[] buffer, int offset, int count) => throw new IOException("Upload interrupted.");
    }
}
