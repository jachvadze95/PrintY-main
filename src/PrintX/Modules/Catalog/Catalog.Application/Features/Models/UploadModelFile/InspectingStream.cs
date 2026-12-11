using Catalog.Domain.Models;

namespace Catalog.Application.Features.Models.UploadModelFile;

/// <summary>
/// A forward-only read stream over an upload that feeds every byte to a <see cref="ModelFileInspector"/> and enforces
/// the size limit while streaming. When the source has more than <c>maxBytes</c>, it reports end of stream at the limit
/// and sets <see cref="Exceeded"/>; the caller must then discard what was stored.
/// </summary>
internal sealed class InspectingStream(Stream source, ModelFileInspector inspector, long maxBytes) : Stream
{
    public bool Exceeded { get; private set; }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        if (!TryLimit(buffer.Length, out var allowed))
        {
            return 0;
        }

        return Account(buffer, source.Read(buffer[..allowed]));
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (!TryLimit(buffer.Length, out var allowed))
        {
            return 0;
        }

        var read = await source.ReadAsync(buffer[..allowed], cancellationToken);
        return Account(buffer.Span, read);
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    // Reads at most one byte past the limit, which is how an oversized upload is noticed.
    private bool TryLimit(int requested, out int allowed)
    {
        allowed = 0;
        if (Exceeded)
        {
            return false;
        }

        allowed = (int)Math.Min(requested, inspector.Length < maxBytes ? maxBytes - inspector.Length + 1 : 1);
        return true;
    }

    private int Account(ReadOnlySpan<byte> buffer, int read)
    {
        if (read == 0)
        {
            return 0;
        }

        if (inspector.Length + read > maxBytes)
        {
            Exceeded = true;
            return 0;
        }

        inspector.Append(buffer[..read]);
        return read;
    }
}
