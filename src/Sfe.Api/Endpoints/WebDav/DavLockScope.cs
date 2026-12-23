namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>What a WebDAV lock locks, and how.</summary>
/// <param name="Path">The locked item's path below the space's top, as the client named it.</param>
/// <param name="Infinite">A folder locked with everything below it (<c>Depth: infinity</c>); else the item
/// alone.</param>
/// <param name="Exclusive">An exclusive lock; else shared (several shared locks may hold one item).</param>
public sealed record DavLockScope(string Path, bool Infinite, bool Exclusive);
