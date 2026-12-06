using Microsoft.Net.Http.Headers;

namespace Otools.Net.Sfe.Api.Security.ExposureChecks;

/// <summary>
/// Headers every answer carries, so that a page of another site cannot frame the app (clickjacking), the browser never
/// guesses a type, links don't tell other sites the app's addresses, and the app's pages run only the app's own
/// scripts. A route that sets its own <c>Content-Security-Policy</c> (the library's files: <see cref="FilePolicy"/>)
/// keeps it. Isolation: the app's windows share nothing with another site's (<c>Cross-Origin-Opener-Policy</c>),
/// another site's page can't load the app's answers into its process (<c>Cross-Origin-Resource-Policy</c>), and
/// devices the app never uses stay closed to whatever it shows (<see cref="PermissionsPolicy"/>).
/// </summary>
public sealed class SecurityHeaders(RequestDelegate next, AppPolicySource appPolicy)
{
    /// <summary>
    /// The app's pages on a server without a data server: scripts, pictures and media of the app only; Angular adds
    /// component styles as &lt;style&gt; elements. Nothing shown under it (a book's chapter, any markup) can fetch
    /// from another site, which would tell that site who reads what, and when.
    /// </summary>
    public static readonly string AppPolicy = AppPolicyFor(null);

    /// <summary>
    /// The app's pages when files are served by <paramref name="dataServer"/> (<c>Sfe:DataServer</c>, null for none):
    /// pictures and media may also come from that server's origin, which runs nothing. A data server whose address has
    /// no fixed origin (a template starting with its placeholder) allows any http(s) origin, as before 1.86.
    /// </summary>
    public static string AppPolicyFor(string? dataServer)
    {
        var extra = dataServer is null ? string.Empty : " " + (OriginOf(dataServer) ?? "http: https:");
        return $"default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: "
            + $"blob:{extra}; "
            + $"media-src 'self' blob:{extra}; connect-src 'self'; font-src 'self' data:; object-src 'none'; "
            + $"base-uri 'self'; "
            + "form-action 'self'; frame-ancestors 'none'";
    }

    /// <summary>
    /// <c>scheme://host[:port]</c> of an http(s) address, placeholders filled; null when it has none.
    /// </summary>
    private static string? OriginOf(string address)
    {
        var filled = address
            .Replace("{url}", "x", StringComparison.Ordinal)
            .Replace("{encodedUrl}", "x", StringComparison.Ordinal);
        var known =
            Uri.TryCreate(filled, UriKind.Absolute, out var uri)
            && uri.Scheme is "http" or "https"
            && address.StartsWith(uri.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase);
        return known ? uri!.GetLeftPart(UriPartial.Authority) : null;
    }

    /// <summary>Swagger UI (<c>api/docs</c>, which needs a right) has scripts of its own inline.</summary>
    public const string DocsPolicy =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; "
        + "img-src 'self' data:; "
        + "object-src 'none'; base-uri 'self'; frame-ancestors 'none'";

    /// <summary>
    /// A file of the library opened by itself: its content is anyone's (a page or an SVG dropped in the library), so it
    /// runs nothing and reaches nothing, as a page of no origin.
    /// </summary>
    public const string FilePolicy = "default-src 'none'; style-src 'unsafe-inline'; sandbox";

    /// <summary>
    /// The page of the Flash viewer's frame (<see cref="FlashPlayerPage"/>), the only one framed by the app.
    /// </summary>
    public const string FlashPlayerPage = "/flash/player.html";

    /// <summary>
    /// Ruffle's own files (scripts, WebAssembly): fetched by the player's frame, which has no origin.
    /// </summary>
    public const string RuffleFiles = "/flash/ruffle";

    /// <summary>
    /// The Flash viewer's frame (agents/docs/features/flash-viewer.md) on the app at <paramref name="origin"/>:
    /// Ruffle compiles WebAssembly (<c>'wasm-unsafe-eval'</c>, on this page only), and the page is sandboxed without
    /// <c>allow-same-origin</c>: it has no origin, so neither Ruffle nor a movie can send the session's cookie, read
    /// the app's storage or reach the page around it. It loads only the app's files; only the app may frame it.
    /// <c>connect-src</c> names the app's origin besides <c>'self'</c>: in a frame of no origin WebKit matches
    /// <c>'self'</c> to nothing for fetches, which refused Ruffle's <c>.wasm</c> and the movie.
    /// </summary>
    public static string FlashPolicyFor(string origin) =>
        $"default-src 'none'; script-src 'self' 'wasm-unsafe-eval'; connect-src 'self' {origin}; "
        + "img-src 'self' data: blob:; media-src 'self' blob:; "
        + "font-src 'self' data:; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'; "
        + "frame-ancestors 'self'; sandbox allow-scripts allow-pointer-lock";

    /// <summary>What the app's pages, and anything framed in them, may never ask for.</summary>
    public const string PermissionsPolicy = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";

    /// <summary>The Flash viewer's files and the movie's (flash links), loaded by the frame of no origin.</summary>
    private static readonly PathString[] LoadedByFlashFrame =
    [
        "/flash",
        ApiRoutes.Base + "/files/flash",
        ApiRoutes.LegacyBase + "/files/flash",
    ];

    /// <summary>
    /// The <c>Cross-Origin-Resource-Policy</c> of the app's answers: its own origin only, or its own site when a data
    /// server is set (<paramref name="dataServer"/>, null for none), which may be this server under a sibling name.
    /// A server of another site gets no session cookie anyway. The Flash frame's files are always open.
    /// </summary>
    public static string ResourcePolicyFor(string? dataServer) => dataServer is null ? "same-origin" : "same-site";

    /// <summary>Adds the security headers to the answer, then hands the request on.</summary>
    public Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path;
        var docs = ApiRoutes.IsDocs(path);
        var flash = path.Equals(FlashPlayerPage, StringComparison.OrdinalIgnoreCase);
        var ruffle = path.StartsWithSegments(RuffleFiles, StringComparison.OrdinalIgnoreCase);
        var openToFlash = LoadedByFlashFrame.Any(p => path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase));
        var shared = ApiRoutes.IsSharePageOrRoute(path);
        var dav = Endpoints.WebDav.DavPaths.IsDav(path);
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers[HeaderNames.XContentTypeOptions] = "nosniff";
            headers[HeaderNames.XFrameOptions] = flash ? "SAMEORIGIN" : "DENY";
            headers["Referrer-Policy"] = "same-origin";
            headers["Cross-Origin-Opener-Policy"] = "same-origin";
            headers["Cross-Origin-Resource-Policy"] =
                openToFlash ? "cross-origin"
                : shared || dav ? "same-origin"
                : appPolicy.ResourcePolicy;
            if (shared)
                AddSharedHeaders(headers);
            if (dav)
                AddDavHeaders(headers);
            headers["Permissions-Policy"] = PermissionsPolicy;
            if (ruffle)
                headers.AccessControlAllowOrigin = "*";
            if (flash)
                headers[HeaderNames.ContentSecurityPolicy] = FlashPolicyFor(OriginOf(context.Request));
            else if (!headers.ContainsKey(HeaderNames.ContentSecurityPolicy))
                headers[HeaderNames.ContentSecurityPolicy] = docs ? DocsPolicy : appPolicy.Current;
            return Task.CompletedTask;
        });
        return next(context);
    }

    /// <summary>
    /// What public shares add (agents/docs/features/public-shares.md): no search engine lists or follows them, and no
    /// shared cache keeps their answers (a route serving files says <c>private</c> itself; the rest is never kept).
    /// </summary>
    private static void AddSharedHeaders(IHeaderDictionary headers)
    {
        headers["X-Robots-Tag"] = "noindex, nofollow";
        if (!headers.ContainsKey(HeaderNames.CacheControl))
            headers[HeaderNames.CacheControl] = "private, no-store";
    }

    /// <summary>
    /// What the network drive adds (agents/docs/features/webdav-server.md): no search engine lists it, and only the
    /// client itself keeps its answers (files by their ETag), never a shared cache.
    /// </summary>
    private static void AddDavHeaders(IHeaderDictionary headers)
    {
        headers["X-Robots-Tag"] = "noindex, nofollow";
        if (!headers.ContainsKey(HeaderNames.CacheControl))
            headers[HeaderNames.CacheControl] = "private, no-cache";
    }

    /// <summary>The app's origin as the visitor reached it (behind a proxy, as it forwards it).</summary>
    private static string OriginOf(HttpRequest request) => $"{request.Scheme}://{request.Host.ToUriComponent()}";
}
