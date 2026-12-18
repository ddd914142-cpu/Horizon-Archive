using System.IO;

namespace HorizonArchive;

/// <summary>Read-only, seekable view over a bounded portion of an owned stream.</summary>
internal sealed class MediaSegmentStream : Stream
{
    private readonly Stream source;
    private readonly long start, length;
    private long position;
    internal MediaSegmentStream(Stream source, long start, long length)
    {
        if (!source.CanRead || !source.CanSeek || start < 0 || length < 0 || start > source.Length || length > source.Length - start) throw new ArgumentOutOfRangeException(nameof(length));
        this.source = source; this.start = start; this.length = length;
        source.Position = start;
    }
    public override bool CanRead => source.CanRead;
    public override bool CanSeek => source.CanSeek;
    public override bool CanWrite => false;
    public override long Length => length;
    public override long Position { get => position; set => Seek(value, SeekOrigin.Begin); }
    public override int Read(byte[] buffer, int offset, int count)
    {
        int read = source.Read(buffer, offset, (int)Math.Min(count, length - position));
        position += read; return read;
    }
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
    {
        int count = (int)Math.Min(buffer.Length, length - position);
        int read = await source.ReadAsync(buffer[..count], token).ConfigureAwait(false);
        position += read; return read;
    }
    public override long Seek(long offset, SeekOrigin origin)
    {
        long next = origin switch { SeekOrigin.Begin => offset, SeekOrigin.Current => checked(position + offset), SeekOrigin.End => checked(length + offset), _ => throw new ArgumentOutOfRangeException(nameof(origin)) };
        if (next < 0 || next > length) throw new IOException("Seek outside media segment.");
        source.Seek(start + next, SeekOrigin.Begin); return position = next;
    }
    protected override void Dispose(bool disposing) { if (disposing) source.Dispose(); base.Dispose(disposing); }
    public override void Flush() { }
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
