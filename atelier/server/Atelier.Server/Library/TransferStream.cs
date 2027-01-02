namespace Atelier.Server.Library;

/// <summary>Why a file did not arrive, in words for the person.</summary>
public sealed class TransferException(string message) : Exception(message);

/// <summary>
/// A file on its way from the Internet. It stops past a size, and tells a broken connection
/// apart from a disk that refuses to write, which are the same kind of error.
/// </summary>
public sealed class TransferStream(Stream source, long maxSize) : Stream
{
    private ReadOnlyMemory<byte> _again;
    private long _read;

    /// <summary>These bytes, already read, come first again.</summary>
    public void PutBack(ReadOnlyMemory<byte> bytes) => _again = bytes;

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellation = default)
    {
        if (_again.Length > 0)
        {
            int count = Math.Min(buffer.Length, _again.Length);
            _again[..count].CopyTo(buffer);
            _again = _again[count..];
            return count;
        }
        int read;
        try
        {
            read = await source.ReadAsync(buffer, cancellation);
        }
        catch (IOException)
        {
            throw new TransferException(Texts.Say($"L’envoi a été coupé. Réessaie."));
        }
        _read += read;
        return _read <= maxSize ? read : throw new TransferException(Texts.Say($"Ce fichier dépasse {maxSize / 1_000_000} Mo."));
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellation) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellation).AsTask();

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
