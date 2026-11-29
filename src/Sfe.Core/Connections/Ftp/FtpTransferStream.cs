using FluentFTP;

namespace Otools.Net.Sfe.Core.Connections.Ftp;

/// <summary>
/// A file's bytes over an FTP data connection. Closing it reads the server's reply on the control connection: a write
/// refused then fails. A read stopped before the file's end (a part of it) leaves the server sending: its session is
/// closed (<see cref="FtpSession.Break"/>) rather than reused out of step.
/// </summary>
internal sealed class FtpTransferStream(Stream data, FtpSession session, bool reading) : Stream
{
    private bool _ended;
    private bool _closed;

    public override bool CanRead => reading;
    public override bool CanSeek => false;
    public override bool CanWrite => !reading;
    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Ended(data.Read(buffer, offset, count));

    public override async ValueTask<int> ReadAsync(
        Memory<byte> buffer,
        CancellationToken cancellationToken = default
    ) => Ended(await data.ReadAsync(buffer, cancellationToken));

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override void Write(byte[] buffer, int offset, int count) => data.Write(buffer, offset, count);

    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
        data.WriteAsync(buffer, cancellationToken);

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override void Flush() => data.Flush();

    public override Task FlushAsync(CancellationToken cancellationToken) => data.FlushAsync(cancellationToken);

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override async ValueTask DisposeAsync()
    {
        if (_closed)
            return;
        _closed = true;
        if (reading && !_ended)
        {
            session.Break();
            await data.DisposeAsync();
        }
        else
        {
            await CloseAsync();
        }
        await base.DisposeAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_closed)
            DisposeAsync().AsTask().GetAwaiter().GetResult();
        base.Dispose(disposing);
    }

    /// <summary>The transfer's reply read; the session closed when the server refused it (and the error thrown).
    /// </summary>
    private async Task CloseAsync()
    {
        try
        {
            if (data is FtpDataStream transfer)
                await transfer.CloseAsync();
            else
                await data.DisposeAsync();
        }
        catch (Exception error) when (error is not FluentFTP.Exceptions.FtpCommandException)
        {
            // A refusal (552: no room) leaves the connection in step; anything else doesn't.
            session.Break();
            throw;
        }
    }

    private int Ended(int read)
    {
        if (read == 0)
            _ended = true;
        return read;
    }
}
