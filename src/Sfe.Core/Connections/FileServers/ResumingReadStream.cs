namespace Otools.Net.Sfe.Core.Connections.FileServers;

/// <summary>
/// A file read through a lent session, which stays lent until the stream is disposed. When the connection is lost
/// during a read, the file is opened again on a new session where the read stopped (at most
/// <see cref="MaxResumes"/> times), so a long download or a video goes on.
/// </summary>
internal sealed class ResumingReadStream(
    RecoveringSession session,
    string path,
    long offset,
    FileServerLease lease,
    Stream inner
) : Stream
{
    /// <summary>Reopenings of one stream: a connection lost again and again is given up on.</summary>
    public const int MaxResumes = 3;

    private FileServerLease? _lease = lease;
    private Stream _inner = inner;
    private long _read;
    private int _resumes;

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => _read;
        set => throw new NotSupportedException();
    }

    /// <summary>Without resuming: callers of a remote file read asynchronously.</summary>
    public override int Read(byte[] buffer, int offset, int count)
    {
        var read = _inner.Read(buffer, offset, count);
        _read += read;
        return read;
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        while (true)
        {
            try
            {
                var read = await _inner.ReadAsync(buffer, cancellationToken);
                _read += read;
                return read;
            }
            catch (Exception error) when (_lease is { } held)
            {
                _lease = null;
                var lost = RecoveringSession.GiveBack(held, error);
                if (!lost || ++_resumes > MaxResumes)
                    throw;
            }
            await ReopenAsync(cancellationToken);
        }
    }

    public override void Flush() { }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override async ValueTask DisposeAsync()
    {
        await CloseInnerAsync();
        await base.DisposeAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
            Interlocked.Exchange(ref _lease, null)?.Dispose();
        }
        base.Dispose(disposing);
    }

    private async Task ReopenAsync(CancellationToken cancellationToken)
    {
        await CloseInnerAsync();
        var at = offset + _read;
        (_lease, _inner) = await session.OpenAsync(
            s => s.OpenReadAsync(path, at, cancellationToken),
            cancellationToken
        );
    }

    /// <summary>The stream of a lost connection may fail to close: it is gone either way.</summary>
    private async Task CloseInnerAsync()
    {
        try
        {
            await _inner.DisposeAsync();
        }
        catch (Exception error) when (error is IOException or RemoteStorageException or ObjectDisposedException)
        {
            // Lost with its connection.
        }
        finally
        {
            Interlocked.Exchange(ref _lease, null)?.Dispose();
        }
    }
}
