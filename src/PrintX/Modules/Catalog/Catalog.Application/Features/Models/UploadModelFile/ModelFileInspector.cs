using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using BuildingBlocks.Domain.Results;
using Catalog.Domain;
using Catalog.Domain.Models;

namespace Catalog.Application.Features.Models.UploadModelFile;

/// <summary>
/// Checks, while the bytes stream past, that an uploaded file's content is what its extension claims (a signature check,
/// not a full parse), and computes its size and SHA-256. Feed every byte to <see cref="Append"/> in order, then call
/// <see cref="Complete"/>. Never holds more than a few hundred bytes of the file in memory.
/// <list type="bullet">
/// <item>STL: binary (header, triangle count and file length agree, at least one triangle) or ASCII (starts with <c>solid</c>, no NUL byte, last line is <c>endsolid</c>).</item>
/// <item>3MF: starts with the ZIP signature <c>PK\x03\x04</c>; <see cref="HasThreeMfModelEntry"/> then checks for <c>3D/3dmodel.model</c>.</item>
/// <item>OBJ: text with no NUL byte and at least one <c>v </c> (vertex) line.</item>
/// </list>
/// </summary>
public sealed class ModelFileInspector(ModelFileFormat format) : IDisposable
{
    public const string ThreeMfModelEntry = "3D/3dmodel.model";

    private const int BinaryStlHeaderLength = 84;
    private const int BinaryStlTriangleLength = 50;
    private const int TailLength = 1024;

    /// <summary>A 3MF with more ZIP entries than this is not accepted: opening a ZIP reads every entry into memory.</summary>
    private const int ThreeMfMaxEntries = 10_000;

    /// <summary>A 3MF whose ZIP central directory is larger than this (1 MiB) is not accepted: ZipArchive reads the whole directory into memory.</summary>
    private const uint ThreeMfMaxDirectoryBytes = 1024 * 1024;

    private static readonly byte[] _zipSignature = [0x50, 0x4B, 0x03, 0x04];

    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private readonly byte[] _head = new byte[BinaryStlHeaderLength];
    private readonly byte[] _tail = new byte[TailLength];
    private int _headLength;
    private int _tailLength;
    private bool _hasNul;
    private bool _foundVertex;
    private int _lineIndex;
    private byte _lineFirst;

    /// <summary>The number of bytes seen.</summary>
    public long Length { get; private set; }

    public void Append(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty)
        {
            return;
        }

        Length += bytes.Length;
        _hash.AppendData(bytes);

        if (_headLength < _head.Length)
        {
            var take = Math.Min(_head.Length - _headLength, bytes.Length);
            bytes[..take].CopyTo(_head.AsSpan(_headLength));
            _headLength += take;
        }

        AppendTail(bytes);

        if (!_hasNul && bytes.Contains((byte)0))
        {
            _hasNul = true;
        }

        if (format == ModelFileFormat.Obj && !_foundVertex)
        {
            ScanForVertex(bytes);
        }
    }

    /// <summary>The SHA-256 of everything appended, 64 lower-case hex characters. Call once, after <see cref="Complete"/>.</summary>
    public string Sha256Hex() => Convert.ToHexStringLower(_hash.GetHashAndReset());

    /// <summary>Whether the bytes seen are a plausible file of the format given to the constructor.</summary>
    public Result Complete()
    {
        if (Length == 0)
        {
            return CatalogErrors.ModelFileEmpty;
        }

        var matches = format switch
        {
            ModelFileFormat.Stl => IsBinaryStl() || IsAsciiStl(),
            ModelFileFormat.ThreeMf => _headLength >= _zipSignature.Length && _head.AsSpan(0, _zipSignature.Length).SequenceEqual(_zipSignature),
            ModelFileFormat.Obj => !_hasNul && _foundVertex,
            _ => false,
        };
        return matches ? Result.Success() : CatalogErrors.ModelFileContentMismatch(format);
    }

    /// <summary>
    /// Whether a stored 3MF (a ZIP) has the <see cref="ThreeMfModelEntry"/> entry. Reads only the ZIP's central
    /// directory, never decompresses an entry; refuses a ZIP with more than 10000 entries or one that is damaged.
    /// </summary>
    public static bool HasThreeMfModelEntry(Stream content)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (!content.CanSeek)
        {
            return false;
        }

        try
        {
            if (!HasAcceptableEntryCount(content))
            {
                return false;
            }

            content.Position = 0;
            using var archive = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true);
            return archive.Entries.Any(e => string.Equals(e.FullName, ThreeMfModelEntry, StringComparison.OrdinalIgnoreCase));
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    public void Dispose() => _hash.Dispose();

    // The end-of-central-directory record (22 bytes plus a comment of at most 65535) holds the entry count.
    private static bool HasAcceptableEntryCount(Stream content)
    {
        const int EndRecordLength = 22;
        const int MaxComment = ushort.MaxValue;
        var length = content.Length;
        if (length < EndRecordLength)
        {
            return false;
        }

        var window = (int)Math.Min(length, EndRecordLength + MaxComment);
        var buffer = new byte[window];
        content.Position = length - window;
        content.ReadExactly(buffer);

        for (var i = window - EndRecordLength; i >= 0; i--)
        {
            if (buffer[i] == 0x50 && buffer[i + 1] == 0x4B && buffer[i + 2] == 0x05 && buffer[i + 3] == 0x06)
            {
                var entries = BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(i + 10));
                var directoryBytes = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(i + 12));
                return entries is > 0 and <= ThreeMfMaxEntries && directoryBytes <= ThreeMfMaxDirectoryBytes;
            }
        }

        return false;
    }

    private bool IsBinaryStl()
    {
        if (Length < BinaryStlHeaderLength || _headLength < BinaryStlHeaderLength)
        {
            return false;
        }

        var triangles = BinaryPrimitives.ReadUInt32LittleEndian(_head.AsSpan(80));
        return triangles > 0 && BinaryStlHeaderLength + (triangles * (long)BinaryStlTriangleLength) == Length;
    }

    private bool IsAsciiStl()
    {
        if (_hasNul || _headLength < 5 || !_head.AsSpan(0, 5).SequenceEqual("solid"u8))
        {
            return false;
        }

        var tail = _tail.AsSpan(0, _tailLength);
        var end = tail.Length;
        while (end > 0 && tail[end - 1] <= (byte)' ')
        {
            end--;
        }

        tail = tail[..end];
        var lastLine = tail[(tail.LastIndexOf((byte)'\n') + 1)..];
        var start = 0;
        while (start < lastLine.Length && lastLine[start] <= (byte)' ')
        {
            start++;
        }

        return lastLine[start..].StartsWith("endsolid"u8);
    }

    private void AppendTail(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= TailLength)
        {
            bytes[^TailLength..].CopyTo(_tail);
            _tailLength = TailLength;
            return;
        }

        var keep = Math.Min(_tailLength, TailLength - bytes.Length);
        if (keep > 0)
        {
            Buffer.BlockCopy(_tail, _tailLength - keep, _tail, 0, keep);
        }

        bytes.CopyTo(_tail.AsSpan(keep));
        _tailLength = keep + bytes.Length;
    }

    // A vertex line starts with "v" and a space or tab, at the very start of a line.
    private void ScanForVertex(ReadOnlySpan<byte> bytes)
    {
        foreach (var b in bytes)
        {
            if (b == (byte)'\n')
            {
                _lineIndex = 0;
                continue;
            }

            if (_lineIndex == 0)
            {
                _lineFirst = b;
            }
            else if (_lineIndex == 1 && _lineFirst == (byte)'v' && b is (byte)' ' or (byte)'\t')
            {
                _foundVertex = true;
                return;
            }

            if (_lineIndex < 2)
            {
                _lineIndex++;
            }
        }
    }
}
