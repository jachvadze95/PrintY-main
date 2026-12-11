using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Catalog.UnitTests.Models;

/// <summary>Small valid files of each format, and broken variants of them.</summary>
internal static class ModelFileTestData
{
    public static byte[] AsciiStl(string name = "cube") =>
        Encoding.ASCII.GetBytes($"solid {name}\n facet normal 0 0 1\n  outer loop\n   vertex 0 0 0\n   vertex 1 0 0\n   vertex 0 1 0\n  endloop\n endfacet\nendsolid {name}\n");

    public static byte[] BinaryStl(int triangles = 2)
    {
        var bytes = new byte[84 + (triangles * 50)];
        Encoding.ASCII.GetBytes("binary stl header").CopyTo(bytes, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(80), (uint)triangles);
        return bytes;
    }

    public static byte[] Obj() => Encoding.ASCII.GetBytes("# cube\nv 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n");

    public static byte[] ThreeMf(string entry = "3D/3dmodel.model")
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(zip.CreateEntry(entry).Open());
            writer.Write("<model/>");
        }

        return stream.ToArray();
    }
}
