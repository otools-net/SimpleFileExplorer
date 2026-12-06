using Otools.Net.Sfe.Core.Files.Writing;

namespace Otools.Net.Sfe.Core.Files.StreamedWrites;

/// <summary>
/// A file being written from a stream into a <c>name.sfe-partial</c> beside its final name
/// (<see cref="StreamedFiles.BeginAsync"/>), shown as being written in open listings. Disposed before it was placed,
/// the partial file goes: a request cut off leaves nothing.
/// </summary>
public sealed class StreamedFile : IAsyncDisposable
{
    private readonly ItemWrite _progress;

    internal StreamedFile(string target, string canonical, string partial, FileStream stream, ItemWrite progress)
    {
        (Target, Canonical, Partial, Stream, _progress) = (target, canonical, partial, stream, progress);
    }

    /// <summary>Its final full path.</summary>
    public string Target { get; }

    /// <summary>Its final path in the library.</summary>
    public string Canonical { get; }

    /// <summary>The partial file written now.</summary>
    internal string Partial { get; }

    /// <summary>The partial file, open to write; null once closed.</summary>
    internal FileStream? Stream { get; private set; }

    /// <summary>The bytes written so far.</summary>
    public long Written { get; private set; }

    /// <summary>It took its name: nothing is left to remove.</summary>
    internal bool Placed { get; set; }

    internal void Add(int bytes)
    {
        Written += bytes;
        _progress.Add(bytes);
    }

    /// <summary>The partial file written to the disk and closed.</summary>
    internal async Task CloseAsync(CancellationToken cancellationToken)
    {
        if (Stream is not { } stream)
            return;
        await stream.FlushAsync(cancellationToken);
        stream.Flush(flushToDisk: true);
        await stream.DisposeAsync();
        Stream = null;
    }

    /// <summary>Ends its progress; the partial file is removed unless it took its name.</summary>
    public async ValueTask DisposeAsync()
    {
        _progress.Dispose();
        if (Stream is { } stream)
            await stream.DisposeAsync();
        Stream = null;
        if (!Placed)
            TryRemove();
    }

    private void TryRemove()
    {
        try
        {
            File.Delete(Partial);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Left as a partial file: the next copy or extraction in that folder removes it.
        }
    }
}
