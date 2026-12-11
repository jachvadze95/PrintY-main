using BuildingBlocks.Testing.Time;
using Catalog.Domain;
using Catalog.Domain.Models;

namespace Catalog.UnitTests.Models;

public sealed class ModelFileTests
{
    private const string Owner = "c4a9e1d2-6b7f-4c38-8e05-9a1b2c3d4e5f";
    private const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData("dragon.STL", ModelFileFormat.Stl)]
    [InlineData("a.b.3MF", ModelFileFormat.ThreeMf)]
    [InlineData("scene.Obj", ModelFileFormat.Obj)]
    public void The_extension_picks_the_format_case_insensitively(string name, ModelFileFormat expected)
    {
        Assert.Equal(expected, ModelFileFormats.FromFileName(name));
    }

    [Theory]
    [InlineData("virus.exe")]
    [InlineData("model")]
    [InlineData("model.stl.exe")]
    [InlineData("model.gcode")]
    [InlineData("")]
    [InlineData(null)]
    public void Any_other_extension_has_no_format(string? name)
    {
        Assert.Null(ModelFileFormats.FromFileName(name));
    }

    [Theory]
    [InlineData("../../etc/passwd.stl", "passwd.stl")]
    [InlineData(@"C:\Users\me\dragon.stl", "dragon.stl")]
    [InlineData("  dragon.stl.. ", "dragon.stl")]
    [InlineData("dra\0gon\r\n.stl", "dragon.stl")]
    [InlineData("evil\u202Elts.exe", "evillts.exe")]
    [InlineData("", "model")]
    [InlineData(null, "model")]
    [InlineData("folder/", "model")]
    public void File_names_are_sanitised_to_a_plain_label(string? raw, string expected)
    {
        Assert.Equal(expected, ModelFile.SanitizeFileName(raw));
    }

    [Fact]
    public void A_long_file_name_keeps_its_end_and_so_its_extension()
    {
        var name = ModelFile.SanitizeFileName(new string('a', 400) + ".stl");

        Assert.Equal(ModelFile.FileNameMaxLength, name.Length);
        Assert.EndsWith(".stl", name, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_stl_is_printable()
    {
        Assert.Equal(
            [true, false, false],
            [.. new[] { ModelFileFormat.Stl, ModelFileFormat.ThreeMf, ModelFileFormat.Obj }.Select(f => Create(f).Value.IsPrintable)]);
    }

    [Theory]
    [InlineData(0L, Hash)]
    [InlineData(-1L, Hash)]
    [InlineData(10L, "short")]
    public void A_file_record_needs_a_size_and_a_sha256(long size, string hash)
    {
        Assert.Equal(CatalogErrors.ModelFileInvalid, ModelFile.Create("catalog/models/a/b.stl", "a.stl", ModelFileFormat.Stl, size, hash, _clock).Error);
    }

    [Fact]
    public void A_model_takes_one_file_and_a_second_is_a_conflict()
    {
        var model = Model.Create(Owner, "Dragon", null, _clock).Value;
        var first = Create(ModelFileFormat.Stl).Value;

        Assert.True(model.AttachFile(first).IsSuccess);
        Assert.Same(first, model.File);
        Assert.Equal(CatalogErrors.ModelFileAlreadyExists, model.AttachFile(Create(ModelFileFormat.Obj).Value).Error);
        Assert.Same(first, model.File);
    }

    private BuildingBlocks.Domain.Results.Result<ModelFile> Create(ModelFileFormat format) =>
        ModelFile.Create($"catalog/models/a/b.{format.Extension()}", "a", format, 10, Hash, _clock);
}
