using System.Text.Json;

namespace Otools.Net.Sfe.Core.Sync.RunFiles;

/// <summary>Writes a file of one JSON item per line (<see cref="SyncLines"/>), replacing one there.</summary>
internal sealed class SyncLineWriter<T>(string path) : IAsyncDisposable
{
    private readonly FileStream _stream = SyncLines.Create(path);

    public long Count { get; private set; }

    public async Task WriteAsync(T item, CancellationToken cancellationToken)
    {
        await JsonSerializer.SerializeAsync(_stream, item, SyncLines.Json, cancellationToken);
        _stream.WriteByte((byte)'\n');
        Count++;
    }

    public ValueTask DisposeAsync() => _stream.DisposeAsync();
}
