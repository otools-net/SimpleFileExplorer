using System.Text.RegularExpressions;
using System.Xml;

namespace Otools.Net.Sfe.Core.Pictures.Design;

/// <summary>
/// What of an SVG drawing may point somewhere (<see cref="SvgCleaner"/>): only inside the drawing (<c>#id</c>,
/// <c>url(#id)</c>) and, for pictures, PNG or JPEG embedded as <c>data:</c>.
/// </summary>
internal static partial class SvgReferences
{
    private const string XmlnsNamespace = "http://www.w3.org/2000/xmlns/";
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    /// <summary>
    /// The attribute the reader is on may be copied: not a namespace declaration (the writer makes its own), an
    /// event handler, <c>xml:base</c>, an <c>href</c> leaving the drawing nor a value with an outside <c>url()</c>.
    /// </summary>
    public static bool IsAllowedAttribute(XmlReader reader)
    {
        var name = reader.LocalName;
        if (reader.NamespaceURI == XmlnsNamespace || (reader.NamespaceURI.Length == 0 && name == "xmlns"))
            return false;
        if (reader.NamespaceURI == XmlNamespace && name == "base")
            return false;
        if (name.StartsWith("on", StringComparison.OrdinalIgnoreCase))
            return false;
        if (name == "href")
            return IsInside(reader.Value) || IsEmbeddedPicture(reader.Value);
        return IsSafeCss(reader.Value);
    }

    /// <summary>
    /// The element the reader is on isn't a picture (<c>image</c>, <c>feImage</c>), or its <c>href</c> is embedded
    /// or inside the drawing.
    /// </summary>
    public static bool IsAllowedPicture(XmlReader reader)
    {
        if (reader.LocalName is not ("image" or "feImage"))
            return true;
        var href = reader.GetAttribute("href") ?? reader.GetAttribute("href", "http://www.w3.org/1999/xlink");
        return href is null || IsInside(href) || IsEmbeddedPicture(href);
    }

    /// <summary>
    /// Style text (a sheet or an attribute's value) reaching nothing outside the drawing: no <c>@import</c>, no
    /// <c>url()</c> but <c>url(#id)</c>, no escapes that could spell them otherwise.
    /// </summary>
    public static bool IsSafeCss(string text)
    {
        if (text.Contains('\\') || text.Contains("@import", StringComparison.OrdinalIgnoreCase))
            return false;
        foreach (Match url in Url().Matches(text))
        {
            if (!url.Groups["target"].Value.StartsWith('#'))
                return false;
        }

        return true;
    }

    private static bool IsInside(string href) => href.TrimStart().StartsWith('#');

    private static bool IsEmbeddedPicture(string href)
    {
        var value = href.TrimStart();
        return value.StartsWith("data:image/png;base64,", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("data:image/jpeg;base64,", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// A style sheet without its <c>@import</c> rules (the rest of it still applies); null when what is left reaches
    /// outside the drawing (<see cref="IsSafeCss"/>).
    /// </summary>
    public static string? CleanStyleSheet(string css)
    {
        var kept = Import().Replace(css, string.Empty);
        return IsSafeCss(kept) ? kept : null;
    }

    /// <summary>An <c>@import</c> rule, up to its semicolon (or the end of the sheet).</summary>
    [GeneratedRegex("@import[^;]*(;|$)", RegexOptions.IgnoreCase)]
    private static partial Regex Import();

    /// <summary><c>url(</c>, spaces and a quote, then what it points to; any case (CSS is case-insensitive).</summary>
    [GeneratedRegex("""url\s*\(\s*["']?\s*(?<target>[^"')\s]*)""", RegexOptions.IgnoreCase)]
    private static partial Regex Url();
}
