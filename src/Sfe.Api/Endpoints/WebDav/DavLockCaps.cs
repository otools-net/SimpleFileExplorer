namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// How many WebDAV locks may be held at once (agents/docs/features/webdav-server-security.md, "Lock exhaustion").
/// </summary>
/// <param name="PerAccount">By one account in a space.</param>
/// <param name="PerSpace">In one space.</param>
public sealed record DavLockCaps(int PerAccount, int PerSpace)
{
    /// <summary>The server's caps: 1 000 per account, 10 000 per space.</summary>
    public static readonly DavLockCaps Usual = new(1_000, 10_000);
}
