namespace Otools.Net.Sfe.Api.Security.PlayerLinks;

/// <summary>A zip asked for, waiting for the browser to download it by its link.</summary>
/// <param name="TenantId">The library.</param>
/// <param name="Caller">Who asked: the link works for them only.</param>
/// <param name="Paths">The files and folders to zip.</param>
/// <param name="Expires">When the link stops working (UTC).</param>
/// <param name="Scope">Where its paths are: null for the library, <c>connection:{id}</c> for a connection's
/// files.</param>
public sealed record PendingArchive(
    int TenantId,
    string Caller,
    IReadOnlyList<string> Paths,
    DateTime Expires,
    string? Scope = null
);
