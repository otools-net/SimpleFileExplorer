namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The network drive's addresses (agents/docs/features/webdav-server.md, §1): <c>/dav/</c> lists the spaces,
/// <c>/dav/{slug}/{path}</c> is a space's folder or file. Not under <c>/api</c>: WebDAV has no versions and clients
/// type the address by hand.
/// </summary>
public static class DavPaths
{
    /// <summary>The base of every WebDAV address, relative to the app's address.</summary>
    public const string Base = "/dav";

    private static readonly PathString BasePath = Base;

    private static readonly PathString[] OfficeProbes = ["/_vti_bin", "/_vti_inf.html"];

    /// <summary>A WebDAV address: <c>/dav</c> or below.</summary>
    public static bool IsDav(PathString path) => path.StartsWithSegments(BasePath, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// What Office asks a server it meets before using WebDAV (FrontPage's addresses): never the client's page.
    /// </summary>
    public static bool IsOfficeProbe(PathString path) =>
        OfficeProbes.Any(probe => path.StartsWithSegments(probe, StringComparison.OrdinalIgnoreCase));
}
