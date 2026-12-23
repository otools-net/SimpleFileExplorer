namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// A WebDAV write lock (RFC 4918, §6; agents/docs/features/webdav-server.md, §4), held in memory only.
/// </summary>
/// <param name="Token">Its token, <c>urn:uuid:…</c>: what the client sends back in <c>If</c> and
/// <c>Lock-Token</c>.</param>
/// <param name="Scope">What it locks, and how.</param>
/// <param name="Holder">Who holds it.</param>
/// <param name="Timeout">How long it lasts once taken or refreshed.</param>
/// <param name="Expires">When it ends unless refreshed.</param>
public sealed record DavLock(
    string Token,
    DavLockScope Scope,
    DavLockHolder Holder,
    TimeSpan Timeout,
    DateTimeOffset Expires
)
{
    /// <summary>The locked item's path below the space's top.</summary>
    public string Path => Scope.Path;

    /// <summary>
    /// It covers <paramref name="path"/>: the path itself, or a path below a lock of everything below.
    /// </summary>
    public bool Covers(string path) =>
        DavLockPaths.Comparer.Equals(Path, path) || (Scope.Infinite && DavLockPaths.IsBelow(path, Path));
}
