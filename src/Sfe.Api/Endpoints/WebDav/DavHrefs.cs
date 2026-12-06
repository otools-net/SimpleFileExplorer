using System.Text.RegularExpressions;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The addresses a WebDAV answer names (<c>href</c>): the app's virtual directory, then the part a trusted proxy said
/// it strips (<see cref="DavPeer"/>), then <c>/dav/</c>, the space's slug and each name encoded.
/// </summary>
public sealed partial class DavHrefs
{
    private const int MaxPrefixLength = 200;

    private readonly string _root;

    private DavHrefs(string root) => _root = root;

    /// <summary>The hrefs of <paramref name="context"/>'s answer.</summary>
    public static DavHrefs Of(HttpContext context)
    {
        var prefix = DavPeer.FromTrustedProxy(context) ? Prefix(context.Request.Headers[DavPeer.PrefixHeader]) : "";
        return new DavHrefs(prefix + context.Request.PathBase.ToUriComponent() + DavPaths.Base + "/");
    }

    /// <summary>The server's root, the collection of the spaces: <c>/dav/</c>.</summary>
    public string Root => _root;

    /// <summary>A space's top: <c>/dav/{slug}/</c>.</summary>
    public string Space(string slug) => _root + Uri.EscapeDataString(slug) + "/";

    /// <summary>A file or folder of a space; a folder's ends with <c>/</c>.</summary>
    public string Item(string slug, IEnumerable<string> segments, bool folder)
    {
        var path = string.Join('/', segments.Select(Uri.EscapeDataString));
        if (path.Length == 0)
            return Space(slug);
        return Space(slug) + path + (folder ? "/" : "");
    }

    /// <summary>The href of a folder's entry named <paramref name="name"/>.</summary>
    public static string Child(string folderHref, string name, bool folder) =>
        folderHref + Uri.EscapeDataString(name) + (folder ? "/" : "");

    /// <summary>The prefix a proxy sent, when it is a plain path of a few segments; empty otherwise.</summary>
    internal static string Prefix(string? sent)
    {
        var prefix = sent?.Trim().TrimEnd('/') ?? "";
        if (prefix.Length is 0 or > MaxPrefixLength || !PrefixPattern().IsMatch(prefix))
            return "";
        var climbs = prefix
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Any(segment => Uri.UnescapeDataString(segment) is "." or "..");
        return climbs ? "" : prefix;
    }

    [GeneratedRegex("^(/[A-Za-z0-9._~!$&'()*+,;=:@%-]+)+$")]
    private static partial Regex PrefixPattern();
}
