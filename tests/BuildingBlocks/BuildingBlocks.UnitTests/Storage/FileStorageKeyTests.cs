using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Results;

namespace BuildingBlocks.UnitTests.Storage;

public sealed class FileStorageKeyTests
{
    /// <summary>Keys that must never reach a disk path: traversal, rooted/absolute, odd separators and Windows quirks.</summary>
    public static TheoryData<string> InvalidKeys =>
    [
        "",
        "..",
        ".",
        "../escape.stl",
        "catalog/../../escape.stl",
        "catalog/..",
        "catalog/./v1.stl",
        "/etc/passwd",
        "/catalog/v1.stl",
        "c:/windows/win.ini",
        "c:escape.stl",
        "C:\\Windows\\win.ini",
        "\\\\server\\share\\v1.stl",
        "catalog\\..\\..\\escape.stl",
        "catalog\\v1.stl",
        "catalog//v1.stl",
        "catalog/",
        "catalog/v1.stl/",
        "%2e%2e/escape.stl",
        "~/escape.stl",
        "catalog/v1.stl\0.png",
        "catalog/v 1.stl",
        "Catalog/v1.stl",
        "catalog/.hidden",
        "catalog/.upload-0123.tmp",
        "catalog/v1.",
        "catalog/v1.stl:stream",
        "con",
        "catalog/nul.txt",
        "catalog/com1",
        "catalog/lpt9.stl",
        "catalog/com0",
        "catalog/lpt0.txt",
        "catalog/models/\u0430bc.stl",
        new string('a', FileStorageKey.MaxLength + 1),
        "catalog/" + new string('a', FileStorageKey.MaxSegmentLength + 1),
    ];

    public static TheoryData<string> ValidKeys =>
    [
        "v1.stl",
        "catalog/models/0193a1b2-7c4e-7d2a-9f3b-1c2d3e4f5a6b/v1.stl",
        "printy/gcode/job_42/plate-1.gcode",
        "a/b/c/d/e/f.bin",
        "console/connected.txt",
        "catalog/v1..stl",
        new string('a', FileStorageKey.MaxSegmentLength),
    ];

    [Theory]
    [MemberData(nameof(InvalidKeys))]
    public void Invalid_keys_are_rejected_as_validation_errors(string key)
    {
        var result = FileStorageKey.Validate(key);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("FileStorage.InvalidKey", result.Error.Code);
    }

    [Fact]
    public void Null_key_is_rejected() =>
        Assert.True(FileStorageKey.Validate(null).IsFailure);

    [Theory]
    [MemberData(nameof(ValidKeys))]
    public void Valid_keys_are_accepted(string key) =>
        Assert.True(FileStorageKey.Validate(key).IsSuccess);

    [Theory]
    [InlineData("")]
    [InlineData("catalog")]
    [InlineData("catalog/")]
    [InlineData("catalog/models/0193")]
    [InlineData("v1.")]
    [InlineData("catalog/models/0193/v1.")]
    [InlineData("con")]
    [InlineData("catalog/con")]
    [InlineData("catalog/v1..")]
    public void Valid_prefixes_are_accepted(string prefix) =>
        Assert.True(FileStorageKey.ValidatePrefix(prefix).IsSuccess);

    [Theory]
    [InlineData("../")]
    [InlineData("/")]
    [InlineData("/catalog")]
    [InlineData("catalog/../")]
    [InlineData("catalog//")]
    [InlineData("c:/")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("catalog/..")]
    [InlineData("catalog/.")]
    [InlineData("catalog/.upload-")]
    [InlineData("catalog\\v1")]
    [InlineData("catalog\\")]
    [InlineData("catalog/c:")]
    [InlineData("Catalog")]
    [InlineData("catalog/con/")]
    [InlineData("catalog/v1./")]
    public void Invalid_prefixes_are_rejected(string prefix) =>
        Assert.Equal("FileStorage.InvalidKey", FileStorageKey.ValidatePrefix(prefix).Error.Code);

    [Fact]
    public void A_prefix_whose_partial_segment_is_longer_than_a_segment_is_rejected() =>
        Assert.True(FileStorageKey.ValidatePrefix("catalog/" + new string('a', FileStorageKey.MaxSegmentLength + 1)).IsFailure);

    [Fact]
    public void A_prefix_longer_than_a_key_is_rejected() =>
        Assert.True(FileStorageKey.ValidatePrefix(new string('a', FileStorageKey.MaxLength + 1)).IsFailure);
}
