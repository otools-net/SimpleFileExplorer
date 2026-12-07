namespace Otools.Net.Sfe.Api;

/// <summary>
/// The API's addresses: the base every route group is mapped under, the groups the request pipeline tells apart, and
/// the links and locations the server hands out. Nothing else in the server writes an <c>api/</c> path
/// (<c>agents/docs/development/api-versioning.md</c>).
/// </summary>
public static class ApiRoutes
{
    /// <summary>The base of every route, relative to the app's address (links keep the virtual directory).</summary>
    public const string LinkBase = "api/v1";

    /// <summary>The base every route group is mapped under.</summary>
    public const string Base = "/" + LinkBase;

    /// <summary>Swagger UI's pages, served by the UI (not routes), outside the API's versions.</summary>
    public const string Docs = "/api/docs";

    /// <summary>The OpenAPI documents.</summary>
    public const string OpenApi = "/openapi";

    /// <summary>
    /// Where a provider sends the browser back after an OAuth sign-in: registered at the provider by administrators
    /// with this unversioned path, so it keeps it for good (answered by v1 through <see cref="LegacyApiPaths"/>,
    /// without the deprecation).
    /// </summary>
    public const string OAuthCallback = "/api/connections/oauth/callback";

    /// <summary>
    /// Where the single sign-on provider sends the browser back (agents/docs/features/single-sign-on.md): registered at
    /// the provider, so unversioned for good as <see cref="OAuthCallback"/>.
    /// </summary>
    public const string SingleSignOnCallback = "/api/session/sso/callback";

    /// <summary>The unversioned base: another name of v1 until SFE 2.0 (<see cref="LegacyApiPaths"/>).</summary>
    public const string LegacyBase = "/api";

    // Anything under /api, whatever its version, Swagger UI included.
    private static readonly PathString Root = LegacyBase;
    private static readonly PathString BasePath = Base;
    private static readonly PathString OAuthCallbackPath = OAuthCallback;
    private static readonly PathString SingleSignOnCallbackPath = SingleSignOnCallback;
    private static readonly PathString DocsPath = Docs;
    private static readonly PathString Migration = Base + "/migration";
    private static readonly PathString HelpPath = Base + "/help";
    private static readonly PathString BrandingPath = Base + "/" + Branding;
    private static readonly PathString SharedPath = SharedRoutes;
    private static readonly PathString SharePagePath = SharePage;

    /// <summary>The group of the routes that people without an account use to open public shares.</summary>
    public const string Shared = "shared";

    /// <summary>Where the routes of public shares for guests are (<see cref="Shared"/>).</summary>
    public const string SharedRoutes = Base + "/" + Shared;

    /// <summary>The client's page that opens a public share (<c>share#&lt;token&gt;</c>).</summary>
    public const string SharePage = "/share";

    // The setup, the installation page, the session and the update page.
    private static readonly PathString[] EntryGroups =
    [
        Base + "/setup",
        Base + "/installation",
        Base + "/session",
        Migration,
    ];

    /// <summary>A path under <c>/api</c>: a route of any version, or Swagger UI.</summary>
    public static bool IsApi(PathString path) => path.StartsWithSegments(Root);

    /// <summary>A path under <c>/api</c> or an OpenAPI document.</summary>
    public static bool IsApiOrDocument(PathString path) => IsApi(path) || path.StartsWithSegments(OpenApi);

    /// <summary>
    /// An unversioned path of a v1 route (<c>/api/tags</c>): not <see cref="Base"/>, nor Swagger UI's pages, nor
    /// another version's.
    /// </summary>
    public static bool IsLegacy(PathString path) =>
        path.StartsWithSegments(Root, out var rest)
        && rest.HasValue
        && !path.StartsWithSegments(BasePath)
        && !IsDocs(path)
        && !IsVersionSegment(rest.Value!);

    /// <summary>
    /// The v1 path of an unversioned one (<see cref="IsLegacy"/>): <c>/api/tags</c> is <c>/api/v1/tags</c>.
    /// </summary>
    public static PathString ToVersioned(PathString legacy) => BasePath.Add(legacy.Value![LegacyBase.Length..]);

    /// <summary>
    /// A return address registered at a provider (<see cref="OAuthCallback"/>, <see cref="SingleSignOnCallback"/>):
    /// unversioned for good.
    /// </summary>
    public static bool IsOAuthCallback(PathString path) =>
        path.Equals(OAuthCallbackPath) || path.Equals(SingleSignOnCallbackPath);

    // "/v2/…": a later version's path, never an alias.
    private static bool IsVersionSegment(string rest)
    {
        var segment = rest[1..].Split('/')[0];
        return segment.Length > 1 && segment[0] == 'v' && segment[1..].All(char.IsAsciiDigit);
    }

    /// <summary>Swagger UI's pages.</summary>
    public static bool IsDocs(PathString path) => path.StartsWithSegments(DocsPath);

    /// <summary>The update page's routes: the only ones answering while the install waits for its update.</summary>
    public static bool IsMigration(PathString path) => path.StartsWithSegments(Migration);

    /// <summary>
    /// The routes that let someone into the server (setup, installation, session, update): they answer before the
    /// setup, to other computers in Local mode, and need no library.
    /// </summary>
    public static bool IsServerEntry(PathString path) => EntryGroups.Any(group => path.StartsWithSegments(group));

    /// <summary>
    /// The routes of public shares (agents/docs/features/public-shares.md): they take the space from the share and
    /// never read the visitor's session, so the space's middleware and the session's own checks leave them alone.
    /// </summary>
    public static bool IsShared(PathString path) => path.StartsWithSegments(SharedPath);

    /// <summary>The page that opens a public share, or one of the routes of public shares.</summary>
    public static bool IsSharePageOrRoute(PathString path) => IsShared(path) || path.Equals(SharePagePath);

    /// <summary>The group of the server's name, colour and pictures (agents/docs/features/branding.md).</summary>
    public const string Branding = "branding";

    /// <summary>
    /// A read of the branding (<see cref="Branding"/>): the name and pictures of the sign-in page and of the top bars.
    /// They answer whatever the server's state: before the setup, while an update waits, to other computers in Local
    /// mode; they need no library.
    /// </summary>
    public static bool IsBrandingRead(HttpRequest request) =>
        request.Path.StartsWithSegments(BrandingPath)
        && (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method));

    /// <summary>The help's routes: they also answer before the setup (its page links to them).</summary>
    public static bool IsHelp(PathString path) => path.StartsWithSegments(HelpPath);

    /// <summary>
    /// A link to <paramref name="route"/>, relative to the app's address: <c>api/files/shared/…</c>.
    /// </summary>
    public static string Link(string route) => $"{LinkBase}/{route}";

    /// <summary>An absolute location of <paramref name="route"/>: <c>/api/tags/12</c>.</summary>
    public static string Location(string route) => $"{Base}/{route}";
}
