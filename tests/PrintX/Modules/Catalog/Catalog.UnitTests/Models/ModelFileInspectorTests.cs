using System.Security.Cryptography;
using System.Text;
using Catalog.Application.Features.Models.UploadModelFile;
using Catalog.Domain;
using Catalog.Domain.Models;

namespace Catalog.UnitTests.Models;

public sealed class ModelFileInspectorTests
{
    [Fact]
    public void Binary_stl_whose_triangle_count_matches_its_length_is_valid()
    {
        Assert.True(Inspect(ModelFileFormat.Stl, ModelFileTestData.BinaryStl()).IsSuccess);
    }

    [Fact]
    public void Binary_stl_that_starts_with_solid_is_still_valid_by_its_length()
    {
        var bytes = ModelFileTestData.BinaryStl();
        "solid in a binary header"u8.CopyTo(bytes);

        Assert.True(Inspect(ModelFileFormat.Stl, bytes).IsSuccess);
    }

    [Fact]
    public void Truncated_binary_stl_is_rejected()
    {
        var bytes = ModelFileTestData.BinaryStl(triangles: 3)[..^10];

        Assert.Equal(CatalogErrors.ModelFileContentMismatch(ModelFileFormat.Stl), Inspect(ModelFileFormat.Stl, bytes).Error);
    }

    [Fact]
    public void Binary_stl_with_zero_triangles_is_rejected()
    {
        Assert.True(Inspect(ModelFileFormat.Stl, ModelFileTestData.BinaryStl(triangles: 0)).IsFailure);
    }

    [Fact]
    public void Ascii_stl_is_valid_with_trailing_whitespace_and_windows_line_ends()
    {
        var text = Encoding.ASCII.GetString(ModelFileTestData.AsciiStl()).Replace("\n", "\r\n", StringComparison.Ordinal) + "  \r\n\r\n";

        Assert.True(Inspect(ModelFileFormat.Stl, Encoding.ASCII.GetBytes(text)).IsSuccess);
    }

    [Fact]
    public void Truncated_ascii_stl_is_rejected()
    {
        var bytes = ModelFileTestData.AsciiStl();

        Assert.True(Inspect(ModelFileFormat.Stl, bytes[..(bytes.Length / 2)]).IsFailure);
    }

    [Fact]
    public void Ascii_stl_with_a_nul_byte_is_rejected()
    {
        var bytes = ModelFileTestData.AsciiStl();
        bytes[20] = 0;

        Assert.True(Inspect(ModelFileFormat.Stl, bytes).IsFailure);
    }

    [Fact]
    public void A_renamed_exe_is_rejected_as_every_format()
    {
        byte[] exe = [.. "MZ"u8, .. new byte[200]];

        Assert.All(Enum.GetValues<ModelFileFormat>(), format => Assert.True(Inspect(format, exe).IsFailure));
    }

    [Theory]
    [InlineData(ModelFileFormat.Stl)]
    [InlineData(ModelFileFormat.ThreeMf)]
    [InlineData(ModelFileFormat.Obj)]
    public void An_empty_file_is_rejected(ModelFileFormat format)
    {
        Assert.Equal(CatalogErrors.ModelFileEmpty, Inspect(format, []).Error);
    }

    [Fact]
    public void An_obj_with_a_vertex_line_is_valid()
    {
        Assert.True(Inspect(ModelFileFormat.Obj, ModelFileTestData.Obj()).IsSuccess);
    }

    [Fact]
    public void An_obj_without_a_vertex_line_is_rejected()
    {
        Assert.True(Inspect(ModelFileFormat.Obj, "# only a comment\nvn 0 0 1\nvt 0 0\n"u8.ToArray()).IsFailure);
    }

    [Fact]
    public void An_obj_with_a_nul_byte_is_rejected()
    {
        var bytes = ModelFileTestData.Obj();
        bytes[^3] = 0;

        Assert.True(Inspect(ModelFileFormat.Obj, bytes).IsFailure);
    }

    [Fact]
    public void An_obj_vertex_line_is_found_across_chunk_boundaries()
    {
        using var inspector = new ModelFileInspector(ModelFileFormat.Obj);
        foreach (var b in ModelFileTestData.Obj())
        {
            inspector.Append([b]);
        }

        Assert.True(inspector.Complete().IsSuccess);
    }

    [Fact]
    public void A_zip_is_valid_as_3mf_by_its_signature_and_a_png_is_not()
    {
        Assert.True(Inspect(ModelFileFormat.ThreeMf, ModelFileTestData.ThreeMf()).IsSuccess);
        Assert.True(Inspect(ModelFileFormat.ThreeMf, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A]).IsFailure);
    }

    [Fact]
    public void A_3mf_needs_the_model_entry()
    {
        using var good = new MemoryStream(ModelFileTestData.ThreeMf());
        using var other = new MemoryStream(ModelFileTestData.ThreeMf("readme.txt"));
        using var damaged = new MemoryStream(ModelFileTestData.ThreeMf()[..40]);

        Assert.True(ModelFileInspector.HasThreeMfModelEntry(good));
        Assert.False(ModelFileInspector.HasThreeMfModelEntry(other));
        Assert.False(ModelFileInspector.HasThreeMfModelEntry(damaged));
    }

    [Fact]
    public void A_3mf_whose_central_directory_claims_more_than_1_MiB_is_refused_without_reading_it()
    {
        var bytes = ModelFileTestData.ThreeMf();
        // The end-of-central-directory record is the last 22 bytes (no comment); its directory size is a UInt32 at offset 12.
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(bytes.Length - 22 + 12), 2 * 1024 * 1024);
        using var stream = new MemoryStream(bytes);

        Assert.False(ModelFileInspector.HasThreeMfModelEntry(stream));
    }

    [Fact]
    public void Size_and_sha256_are_of_the_whole_content_however_it_is_chunked()
    {
        var bytes = ModelFileTestData.AsciiStl();
        using var inspector = new ModelFileInspector(ModelFileFormat.Stl);
        inspector.Append(bytes.AsSpan(0, 7));
        inspector.Append(bytes.AsSpan(7));

        Assert.Equal(bytes.Length, inspector.Length);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), inspector.Sha256Hex());
    }

    [Fact]
    public void The_ascii_end_marker_is_found_when_the_file_is_larger_than_the_tail_window()
    {
        var bytes = Encoding.ASCII.GetBytes("solid big\n" + string.Concat(Enumerable.Repeat("facet normal 0 0 1\n", 500)) + "endsolid big\n");

        Assert.True(Inspect(ModelFileFormat.Stl, bytes).IsSuccess);
    }

    private static BuildingBlocks.Domain.Results.Result Inspect(ModelFileFormat format, byte[] bytes)
    {
        using var inspector = new ModelFileInspector(format);
        inspector.Append(bytes);
        return inspector.Complete();
    }
}
