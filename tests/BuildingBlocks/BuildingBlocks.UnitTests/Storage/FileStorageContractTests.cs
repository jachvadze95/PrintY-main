using System.Text;
using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Results;

namespace BuildingBlocks.UnitTests.Storage;

/// <summary>
/// Behaviour every <see cref="IFileStorage"/> adapter shares, so the in-memory fake stays faithful to
/// the real adapters. Each adapter's test class derives from this one.
/// </summary>
public abstract class FileStorageContractTests
{
    private const string Key = "catalog/models/0193a1b2/v1.stl";

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    protected abstract IFileStorage Storage { get; }

    public static TheoryData<string> TraversalKeys =>
    [
        "../escape.stl",
        "catalog/../../escape.stl",
        "/etc/passwd",
        "c:/windows/win.ini",
        "catalog\\..\\..\\escape.stl",
        "\\\\server\\share\\escape.stl",
    ];

    [Fact]
    public async Task Saved_content_can_be_read_back()
    {
        await SaveTextAsync(Key, "solid cube");

        Assert.Equal("solid cube", await ReadTextAsync(Key));
    }

    [Fact]
    public async Task Saving_an_existing_key_replaces_the_content()
    {
        await SaveTextAsync(Key, "first");

        await SaveTextAsync(Key, "second");

        Assert.Equal("second", await ReadTextAsync(Key));
    }

    [Fact]
    public async Task Opening_a_missing_key_fails_with_not_found()
    {
        var result = await Storage.OpenReadAsync(Key, Ct);

        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Equal("FileStorage.NotFound", result.Error.Code);
    }

    [Fact]
    public async Task Opening_a_folder_like_prefix_of_a_key_fails_with_not_found()
    {
        await SaveTextAsync(Key, "x");

        var result = await Storage.OpenReadAsync("catalog/models", Ct);

        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }

    [Fact]
    public async Task Exists_is_true_after_save_and_false_after_delete()
    {
        await SaveTextAsync(Key, "x");
        var before = await Storage.ExistsAsync(Key, Ct);

        var deleted = await Storage.DeleteAsync(Key, Ct);
        var after = await Storage.ExistsAsync(Key, Ct);

        Assert.True(before.Value);
        Assert.True(deleted.IsSuccess);
        Assert.False(after.Value);
    }

    [Fact]
    public async Task Deleting_a_missing_key_succeeds()
    {
        var result = await Storage.DeleteAsync(Key, Ct);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task List_returns_keys_starting_with_the_prefix_in_ordinal_order()
    {
        await SaveTextAsync("catalog/models/02/v1.stl", "x");
        await SaveTextAsync("catalog/models/01/v2.stl", "x");
        await SaveTextAsync("catalog/models/01/v1.stl", "x");
        await SaveTextAsync("catalog/thumbs/01.png", "x");

        var result = await Storage.ListAsync("catalog/models/", Ct);

        Assert.Equal(["catalog/models/01/v1.stl", "catalog/models/01/v2.stl", "catalog/models/02/v1.stl"], result.Value);
    }

    [Fact]
    public async Task List_matches_a_partial_last_segment()
    {
        await SaveTextAsync("catalog/models/0193/v1.stl", "x");
        await SaveTextAsync("catalog/models/0194/v1.stl", "x");

        var result = await Storage.ListAsync("catalog/models/0193", Ct);

        Assert.Equal(["catalog/models/0193/v1.stl"], result.Value);
    }

    [Fact]
    public async Task List_matches_a_partial_last_segment_ending_with_a_dot()
    {
        await SaveTextAsync("catalog/models/0193/v1.stl", "x");
        await SaveTextAsync("catalog/models/0193/v12.stl", "x");

        var result = await Storage.ListAsync("catalog/models/0193/v1.", Ct);

        Assert.Equal(["catalog/models/0193/v1.stl"], result.Value);
    }

    [Fact]
    public async Task List_matches_a_partial_segment_that_is_a_device_name_stem()
    {
        await SaveTextAsync("console/connected.txt", "x");
        await SaveTextAsync("catalog/v1.stl", "x");

        var result = await Storage.ListAsync("con", Ct);

        Assert.Equal(["console/connected.txt"], result.Value);
    }

    [Fact]
    public async Task List_with_an_empty_prefix_returns_every_key()
    {
        await SaveTextAsync("b.bin", "x");
        await SaveTextAsync("a/c.bin", "x");

        var result = await Storage.ListAsync(string.Empty, Ct);

        Assert.Equal(["a/c.bin", "b.bin"], result.Value);
    }

    [Fact]
    public async Task List_of_an_unknown_prefix_is_empty()
    {
        var result = await Storage.ListAsync("nothing/here/", Ct);

        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task Saving_under_an_existing_key_as_if_it_were_a_folder_fails_with_conflict()
    {
        await SaveTextAsync("catalog/model", "x");

        var result = await Storage.SaveAsync("catalog/model/v1.stl", Text("y"), Ct);

        Assert.Equal(ErrorType.Conflict, result.Error.Type);
    }

    [Fact]
    public async Task Saving_a_key_that_is_a_folder_of_other_keys_fails_with_conflict()
    {
        await SaveTextAsync("catalog/model/v1.stl", "x");

        var result = await Storage.SaveAsync("catalog/model", Text("y"), Ct);

        Assert.Equal(ErrorType.Conflict, result.Error.Type);
    }

    [Fact]
    public async Task Deleting_the_last_key_under_a_folder_frees_that_name_as_a_key()
    {
        await SaveTextAsync("a/b.bin", "x");
        await Storage.DeleteAsync("a/b.bin", Ct);

        var result = await Storage.SaveAsync("a", Text("y"), Ct);

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [MemberData(nameof(TraversalKeys))]
    public async Task Save_rejects_traversal_keys(string key)
    {
        var result = await Storage.SaveAsync(key, Text("x"), Ct);

        Assert.Equal("FileStorage.InvalidKey", result.Error.Code);
    }

    [Theory]
    [MemberData(nameof(TraversalKeys))]
    public async Task Open_rejects_traversal_keys(string key)
    {
        var result = await Storage.OpenReadAsync(key, Ct);

        Assert.Equal("FileStorage.InvalidKey", result.Error.Code);
    }

    [Theory]
    [MemberData(nameof(TraversalKeys))]
    public async Task Exists_rejects_traversal_keys(string key)
    {
        var result = await Storage.ExistsAsync(key, Ct);

        Assert.Equal("FileStorage.InvalidKey", result.Error.Code);
    }

    [Theory]
    [MemberData(nameof(TraversalKeys))]
    public async Task Delete_rejects_traversal_keys(string key)
    {
        var result = await Storage.DeleteAsync(key, Ct);

        Assert.Equal("FileStorage.InvalidKey", result.Error.Code);
    }

    [Theory]
    [InlineData("../")]
    [InlineData("/")]
    [InlineData("c:/")]
    [InlineData("catalog/../../")]
    [InlineData("..")]
    [InlineData("catalog/..")]
    [InlineData("catalog\\..")]
    [InlineData("catalog\\")]
    public async Task List_rejects_traversal_prefixes(string prefix)
    {
        var result = await Storage.ListAsync(prefix, Ct);

        Assert.Equal("FileStorage.InvalidKey", result.Error.Code);
    }

    protected static MemoryStream Text(string content) => new(Encoding.UTF8.GetBytes(content));

    protected async Task SaveTextAsync(string key, string content)
    {
        using var stream = Text(content);
        var result = await Storage.SaveAsync(key, stream, Ct);
        Assert.True(result.IsSuccess);
    }

    protected async Task<string> ReadTextAsync(string key)
    {
        var result = await Storage.OpenReadAsync(key, Ct);
        await using var stream = result.Value;
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return await reader.ReadToEndAsync(Ct);
    }
}
