using System.Collections.Concurrent;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The previous versions the network drive's saves keep (agents/docs/features/webdav-server.md, PUT): one per token and
/// file per <see cref="Window"/>. A client saving a file every few seconds would otherwise fill the trash; the
/// later saves of the window replace the content without a new version. Memory only: a restart starts new windows.
/// </summary>
public sealed class DavVersionWindows(TimeProvider time)
{
    /// <summary>How long after a version is kept the same token's saves of the file keep none.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    private const int Sweep = 10_000;

    private readonly ConcurrentDictionary<(int Space, int? Token, string Path), DateTimeOffset> _kept = new();

    /// <summary>A save of <paramref name="path"/> (canonical) now keeps a version: none kept in the window.</summary>
    public bool Keeps(int space, int? token, string path) =>
        !_kept.TryGetValue(Key(space, token, path), out var since) || time.GetUtcNow() - since >= Window;

    /// <summary>A version of <paramref name="path"/> was kept now: the window starts.</summary>
    public void Kept(int space, int? token, string path)
    {
        if (_kept.Count >= Sweep)
            ForgetOld();
        _kept[Key(space, token, path)] = time.GetUtcNow();
    }

    private void ForgetOld()
    {
        var limit = time.GetUtcNow() - Window;
        foreach (var (key, since) in _kept)
        {
            if (since < limit)
                _kept.TryRemove(key, out _);
        }
    }

    private static (int, int?, string) Key(int space, int? token, string path) =>
        (space, token, path.ToLowerInvariant());
}
