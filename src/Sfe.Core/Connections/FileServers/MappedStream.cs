namespace Otools.Net.Sfe.Core.Connections.FileServers;

/// <summary>
/// A protocol's file stream whose failures come out as <see cref="RemoteStorageException"/>s (<paramref name="map"/>
/// answers null for those that go on as they are: a cancellation), as every other failure of a file server.
/// </summary>
public sealed class MappedStream(Stream inner, Func<Exception, RemoteStorageException?> map) : Stream
{
    /// <inheritdoc/>
    public override bool CanRead => inner.CanRead;

    /// <inheritdoc/>
    public override bool CanSeek => false;

    /// <inheritdoc/>
    public override bool CanWrite => inner.CanWrite;

    /// <inheritdoc/>
    public override long Length => inner.Length;

    /// <inheritdoc/>
    public override long Position
    {
        get => inner.Position;
        set => throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count) => Mapped(() => inner.Read(buffer, offset, count));

    /// <inheritdoc/>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        try
        {
            return await inner.ReadAsync(buffer, cancellationToken);
        }
        catch (Exception error) when (map(error) is { } mapped && !ReferenceEquals(mapped, error))
        {
            throw mapped;
        }
    }

    /// <inheritdoc/>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count) =>
        Mapped(() =>
        {
            inner.Write(buffer, offset, count);
            return 0;
        });

    /// <inheritdoc/>
    public override async ValueTask WriteAsync(
        ReadOnlyMemory<byte> buffer,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await inner.WriteAsync(buffer, cancellationToken);
        }
        catch (Exception error) when (map(error) is { } mapped && !ReferenceEquals(mapped, error))
        {
            throw mapped;
        }
    }

    /// <inheritdoc/>
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc/>
    public override void Flush() =>
        Mapped(() =>
        {
            inner.Flush();
            return 0;
        });

    /// <inheritdoc/>
    public override async Task FlushAsync(CancellationToken cancellationToken)
    {
        try
        {
            await inner.FlushAsync(cancellationToken);
        }
        catch (Exception error) when (map(error) is { } mapped && !ReferenceEquals(mapped, error))
        {
            throw mapped;
        }
    }

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override async ValueTask DisposeAsync()
    {
        try
        {
            await inner.DisposeAsync();
        }
        catch (Exception error) when (map(error) is { } mapped && !ReferenceEquals(mapped, error))
        {
            throw mapped;
        }
        await base.DisposeAsync();
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Mapped(() =>
            {
                inner.Dispose();
                return 0;
            });
        }
        base.Dispose(disposing);
    }

    private T Mapped<T>(Func<T> call)
    {
        try
        {
            return call();
        }
        catch (Exception error) when (map(error) is { } mapped && !ReferenceEquals(mapped, error))
        {
            throw mapped;
        }
    }
}
