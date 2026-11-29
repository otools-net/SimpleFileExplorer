namespace Otools.Net.Sfe.Core.Connections.FileServers;

/// <summary>
/// A file written through a lent session, which stays lent until the stream is disposed; a failure gives it back as
/// <see cref="RecoveringSession.GiveBack">broken or not</see>. Nothing is written again: the bytes sent are the
/// caller's (an upload's part is sent again from where the file stands).
/// </summary>
internal sealed class LeasedStream(FileServerLease lease, Stream inner) : Stream
{
    private bool _givenBack;

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count) => Watch(() => inner.Write(buffer, offset, count));

    public override async ValueTask WriteAsync(
        ReadOnlyMemory<byte> buffer,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await inner.WriteAsync(buffer, cancellationToken);
        }
        catch (Exception error)
        {
            Fail(error);
            throw;
        }
    }

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override void Flush() => Watch(inner.Flush);

    public override async Task FlushAsync(CancellationToken cancellationToken)
    {
        try
        {
            await inner.FlushAsync(cancellationToken);
        }
        catch (Exception error)
        {
            Fail(error);
            throw;
        }
    }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override async ValueTask DisposeAsync()
    {
        try
        {
            // Disposing sends what the inner stream still holds.
            await inner.DisposeAsync();
        }
        catch (Exception error)
        {
            Fail(error);
            throw;
        }
        finally
        {
            GiveBack();
        }
        await base.DisposeAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            try
            {
                Watch(inner.Dispose);
            }
            finally
            {
                GiveBack();
            }
        }
        base.Dispose(disposing);
    }

    private void Watch(Action write)
    {
        try
        {
            write();
        }
        catch (Exception error)
        {
            Fail(error);
            throw;
        }
    }

    private void Fail(Exception error)
    {
        if (_givenBack)
            return;
        _givenBack = true;
        RecoveringSession.GiveBack(lease, error);
    }

    private void GiveBack()
    {
        if (_givenBack)
            return;
        _givenBack = true;
        lease.Dispose();
    }
}
